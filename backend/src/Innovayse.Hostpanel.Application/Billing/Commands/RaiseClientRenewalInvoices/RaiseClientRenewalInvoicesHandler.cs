using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Extensions;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Domains.Extensions;
using Innovayse.Hostpanel.Application.Domains.Queries.GetTldRenewPrice;
using Innovayse.Hostpanel.Application.Orders.Queries.ListPendingDomainRenewOrderInvoices;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Application.Services.Extensions;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Domains.Events;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Billing.Commands.RaiseClientRenewalInvoices;

/// <summary>
/// Handles <see cref="RaiseClientRenewalInvoicesCommand"/>: finds the client's services and domains
/// inside the lead time that are not already invoiced for their next period, prices them, raises one
/// invoice (or one per line under <c>SeparateInvoices</c>), and applies credit. Nothing is extended
/// here: that happens only when the line is paid (<c>ApplyPaidRenewalsCommand</c>).
/// <para>
/// With <see cref="RaiseClientRenewalInvoicesCommand.TrialServiceId"/> it raises the conversion invoice of that
/// trial instead: one invoice with only that service's line, due on
/// <see cref="RaiseClientRenewalInvoicesCommand.DueAt"/>, under the same client checks, lock and credit rules.
/// </para>
/// <para>
/// Due date: the earliest period start on the invoice when that is still ahead; when a period
/// already started (a back-dated renewal date, a service catching up after a missed payment) the
/// client gets the normal payment window instead, now plus <c>invoice_days_before</c>, capped at
/// the earliest period on the invoice that has not started yet, so a back-dated line never pushes a
/// future one past its own start.
/// </para>
/// </summary>
/// <remarks>
/// Duplicate rule: any renewal line for the target on a still-open invoice blocks a new one; so does
/// any line on a paid invoice that is not applied yet (its extension is still pending, a registrar
/// claim left for staff, say, so an edited date must not bill the same term again); and a line for
/// this exact period blocks it on every invoice except a cancelled one, so a paid, overdue or
/// refunded period is never re-billed automatically, while a cancelled one is re-raised on the next
/// run while still due (stopping renewal is manual billing, <c>AutoRenew</c> off, set from the service automation section).
/// </remarks>
public sealed class RaiseClientRenewalInvoicesHandler
{
    /// <summary>Statuses of an invoice that is still open, so it blocks a second renewal of the same target.</summary>
    private static readonly InvoiceStatus[] OpenStatuses = RenewalInvoiceStatuses.Open;

    /// <summary>
    /// Statuses of a renew order's invoice while the order still blocks the auto-renewal: open, or
    /// paid with the order not fulfilled yet (the registrar renewal is still in flight).
    /// </summary>
    private static readonly InvoiceStatus[] RenewOrderBlockingStatuses = [.. RenewalInvoiceStatuses.Open, .. Invoice.PaidStatuses];

    /// <summary>Invoices and currencies.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Takes applied credit off the client's balance in the same save as the invoice.</summary>
    private readonly IClientCredit _clientCredit;

    /// <summary>The client's billing currency.</summary>
    private readonly IPayerCurrencyResolver _payerCurrency;

    /// <summary>Lead time and credit switch.</summary>
    private readonly RenewalSettingsReader _settings;

    /// <summary>The tax rate the client's renewal invoices are raised at.</summary>
    private readonly ClientTaxRateResolver _taxRates;

    /// <summary>Reads the client's brief, the due services, domains, products, renew orders and TLD prices from their modules, and alerts staff about unpriceable domains.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<RaiseClientRenewalInvoicesHandler> _logger;

    /// <summary>The clock every moment in this handler is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Records the activity log line of a staff-requested run, saved with the invoices it raised.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">Invoices and currencies.</param>
    /// <param name="clientCredit">Takes applied credit off the client's balance in the same save as the invoice.</param>
    /// <param name="payerCurrency">The client's billing currency.</param>
    /// <param name="settings">Lead time and credit switch.</param>
    /// <param name="taxRates">The tax rate the client's renewal invoices are raised at.</param>
    /// <param name="bus">Reads the client's brief, the due services, domains, products, renew orders and TLD prices from their modules, and alerts staff about unpriceable domains.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="clock">The clock the current moment is read from.</param>
    /// <param name="activity">Records the activity log line of a staff-requested run, saved with the invoices it raised.</param>
    public RaiseClientRenewalInvoicesHandler(
        IHostpanelDbContext context, IClientCredit clientCredit, IPayerCurrencyResolver payerCurrency, RenewalSettingsReader settings,
        ClientTaxRateResolver taxRates, IMessageBus bus, ILogger<RaiseClientRenewalInvoicesHandler> logger,
        IClock clock, IActivityLogger activity)
    {
        _context = context;
        _clientCredit = clientCredit;
        _payerCurrency = payerCurrency;
        _settings = settings;
        _taxRates = taxRates;
        _bus = bus;
        _logger = logger;
        _clock = clock;
        _activity = activity;
    }

    /// <summary>Raises the client's due renewal invoices.</summary>
    /// <param name="cmd">The client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The number of invoices raised, <c>CLIENT_NOT_FOUND</c>, or <c>CLIENT_SUSPENDED</c> / <c>CLIENT_CLOSED</c> when the
    /// account is not billed.
    /// </returns>
    public async Task<Result<int>> HandleAsync(RaiseClientRenewalInvoicesCommand cmd, CancellationToken ct)
    {
        var client = await _bus.FindClientBriefAsync(cmd.ClientId, withEmail: false, ct);
        if (client is null)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.CLIENT_NOT_FOUND);
        }

        // A suspended or closed account is not billed: its renewals wait for staff (suspended) or never come (closed).
        var mayBill = client.Status.EnsureMayTransact();
        if (mayBill.IsFailure)
        {
            return Result<int>.FailureCode(mayBill.ErrorCode!);
        }

        // One run per client at a time. The duplicate guard below reads the client's open renewal lines and
        // then inserts, which two callers (the daily sweep and a staff click, or two instances) could
        // interleave and both pass. The transaction-scoped advisory lock makes the second caller wait until
        // the first has committed; Postgres then reads the first caller's invoice, so its guard refuses.
        await using var transaction = await _context.BeginTransactionAsync(ct);
        await _context.LockForTransactionAsync(LockKeyOf(client.Id), ct);

        // Read again under the lock: a run that held it before us may have applied credit to its invoices, and the balance
        // read above, before the wait, would let this run apply the same money a second time.
        client = await _bus.FindClientBriefAsync(cmd.ClientId, withEmail: false, ct);
        if (client is null)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.CLIENT_NOT_FOUND);
        }

        mayBill = client.Status.EnsureMayTransact();
        if (mayBill.IsFailure)
        {
            return Result<int>.FailureCode(mayBill.ErrorCode!);
        }

        var settings = await _settings.ReadAsync(ct);
        var now = _clock.UtcNow;
        var horizon = now.AddDays(settings.InvoiceDaysBefore);
        var payer = await _payerCurrency.ForClientAsync(client.Id, ct);

        var lines = new List<PendingLine>();
        if (cmd.TrialServiceId is { } trialServiceId)
        {
            lines.AddRange(await TrialConversionLinesAsync(client.Id, trialServiceId, ct));
        }
        else
        {
            lines.AddRange(await DueServiceLinesAsync(client.Id, now, horizon, ct));
            lines.AddRange(await DueDomainLinesAsync(client.Id, now, settings, payer, ct));
        }

        if (lines.Count == 0)
        {
            return Result.Success(0);
        }

        var groups = client.Settings.SeparateInvoices ? lines.Select(l => new[] { l }) : [lines.ToArray()];
        // The balance carries no currency of its own: it is held in the client's billing currency, the
        // one IPayerCurrencyResolver answers and every invoice of this client is raised in (payer.Code),
        // so it is applied as is. Converting here would charge the client a rate on their own money.
        var credit = client.CreditBalance;
        var raised = 0;
        foreach (var group in groups)
        {
            var invoice = Invoice.Create(client.Id, cmd.DueAt ?? DueDateOf(group, now, settings.InvoiceDaysBefore), payer.Code, now);
            foreach (var line in group)
            {
                line.AddTo(invoice);
            }

            // After the lines and before the credit below: the credit is taken off the taxed total.
            ClientTaxRateResolver.Apply(invoice, await _taxRates.ForInvoiceAsync(client, invoice, ct));

            Transaction? creditLine = null;
            if (settings.AutoApplyCredit && credit > 0 && invoice.Total > 0)
            {
                var amount = Math.Min(credit, invoice.Total);
                var applied = await _clientCredit.ApplyFromBalanceAsync(invoice, amount, CreditMovementType.RenewalAutoApplied, ct);
                if (applied.IsFailure)
                {
                    return Result<int>.FailureCode(applied.ErrorCode!);
                }

                creditLine = applied.Value;
                credit -= amount;
            }

            _context.Invoices.Add(invoice);
            await _context.SaveChangesAsync(ct);

            // The invoice has its id now: the credit-only history line, written before it existed, is tied to it.
            if (creditLine is not null)
            {
                creditLine.LinkToInvoice(invoice.Id);
                await _context.SaveChangesAsync(ct);
            }

            if (invoice.Total == 0)
            {
                // Credit (or a zero-price service) covered it. Marked paid only after the first save:
                // PaymentReceivedEvent is built with the invoice id at MarkPaid time (not deferred),
                // and before the save that id is 0. No ledger row: the money was booked when the
                // credit was added. The payment event's
                // fast path (or the daily sweep) then applies the renewal.
                invoice.MarkPaid(PaymentMethodNames.CreditBalance, now);
                await _context.SaveChangesAsync(ct);
            }

            raised++;

            _logger.LogInformation(
                "Raised renewal invoice {InvoiceId} for client {ClientId} with {Count} lines.", invoice.Id, client.Id, group.Length);
        }

        if (cmd.Manual)
        {
            await _activity.RecordAsync(
                new ActivityLogEntry(client.Id, $"Generated Renewal Invoices - Client ID: {client.Id}, Invoices: {raised}"), ct);
            await _context.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return Result.Success(raised);
    }

    /// <summary>The advisory lock key that serialises renewal invoicing for one client.</summary>
    /// <param name="clientId">The client.</param>
    /// <returns>The key; the same client always maps to the same text.</returns>
    public static string LockKeyOf(int clientId) => $"renewal-invoices:client:{clientId}";

    /// <summary>
    /// The due date of an invoice carrying <paramref name="group"/>: the earliest period start when it
    /// is still ahead; otherwise now plus the lead time, capped at the earliest start still ahead.
    /// </summary>
    /// <param name="group">The lines on the invoice.</param>
    /// <param name="now">The moment of this run.</param>
    /// <param name="leadDays">The configured <c>invoice_days_before</c>.</param>
    /// <returns>The due date.</returns>
    private static DateTimeOffset DueDateOf(IReadOnlyCollection<PendingLine> group, DateTimeOffset now, int leadDays)
    {
        var earliest = group.Min(l => l.Start);
        if (earliest >= now)
        {
            return earliest;
        }

        // A period that already started would otherwise be born overdue, and suspended after the
        // grace, before the client could see the invoice. It gets the normal payment window.
        var window = now.AddDays(leadDays);
        var earliestFuture = group.Where(l => l.Start >= now).Select(l => (DateTimeOffset?)l.Start).Min() ?? DateTimeOffset.MaxValue;
        return window < earliestFuture ? window : earliestFuture;
    }

    /// <summary>The client's services due a renewal line.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="now">The moment of this run.</param>
    /// <param name="horizon">Now plus the lead time.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lines to raise.</returns>
    /// <exception cref="InvalidOperationException">A service names a product that does not exist, so the database is broken.</exception>
    /// <remarks>
    /// A service set to terminate at the end of its cycle, or with an open cancellation request, is
    /// not invoiced. Termination of those is someone else's job; when its renewal date has already
    /// passed it is running unbilled, and a Warning says so on every run until it is terminated.
    /// </remarks>
    private async Task<List<PendingLine>> DueServiceLinesAsync(int clientId, DateTimeOffset now, DateTimeOffset horizon, CancellationToken ct)
    {
        // AutoTerminateEndOfCycle is filtered below rather than by the query, so a lapsed one can be reported.
        var services = await _bus.GetRenewableServicesAsync(clientId, horizon, ct);
        if (services.Count == 0)
        {
            return [];
        }

        // FK_ClientServices_Products_ProductId restricts deleting a product that has services, so every product is there.
        var productIds = services.Select(s => s.ProductId).Distinct().ToList();
        var products = await _bus.GetRequiredProductSummariesByIdAsync(productIds, ct);

        var result = new List<PendingLine>();
        foreach (var service in services)
        {
            if (service.EndsAtPeriodEnd())
            {
                if (service.NextRenewalAt < now)
                {
                    _logger.LogWarning(
                        "Service {ServiceId} is running past its paid period without billing (renewal date {NextRenewalAt:u}; {Why}); terminate it or clear the flag.",
                        service.Id,
                        service.NextRenewalAt,
                        service.AutoTerminateEndOfCycle ? "set to terminate at the end of its cycle" : "open cancellation request");
                }

                continue;
            }

            if (await ServiceLineAsync(service, products[service.ProductId], ct) is { } line)
            {
                result.Add(line);
            }
        }

        return result;
    }

    /// <summary>
    /// The options of <paramref name="service"/> that are billed on a line of their own: those that cost something, so the
    /// base line is the recurring amount less them and the invoice total is unchanged. None when the options do not fit
    /// inside the recurring amount (an amount edited below them), so the service is billed as one line, as before.
    /// </summary>
    /// <param name="service">The service due.</param>
    /// <returns>The options to itemise, in the order they were chosen.</returns>
    private static IReadOnlyList<ServiceOptionDto> PricedOptions(RenewableServiceDto service)
    {
        var priced = service.Options.Where(o => o.RecurringAmount > 0m).ToList();
        return priced.Sum(o => o.RecurringAmount) <= service.RecurringAmount ? priced : [];
    }

    /// <summary>The invoice text of an option line: the product, the group's question and the answer, as an order's option line reads.</summary>
    /// <param name="productName">The product the service was ordered from.</param>
    /// <param name="option">The option.</param>
    /// <returns>The description, at most <see cref="InvoiceItem.DescriptionMaxLength"/> characters.</returns>
    private static string DescribeOption(string productName, ServiceOptionDto option)
    {
        var value = option.TextValue ?? option.OptionName;
        var answer = value is null ? string.Empty : $": {value}";
        var quantity = option.Quantity > 1 ? $" x {option.Quantity}" : string.Empty;
        var text = $"Renewal: {productName} - {option.GroupName}{answer}{quantity}";
        return text.Length > InvoiceItem.DescriptionMaxLength ? text[..InvoiceItem.DescriptionMaxLength] : text;
    }

    /// <summary>The line of a converted trial's first paid period, when the trial still awaits that payment.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="serviceId">The trial service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The one line to raise, or none.</returns>
    /// <remarks>
    /// Read through its own query, not <c>GetRenewableServices</c>, which leaves running trials out of the
    /// sweep. Nothing is raised for a service of another client, a trial not awaiting payment, a service set to
    /// end (termination is the trial job's), a negative price, or a period already invoiced, so a repeated
    /// conversion raises the invoice once.
    /// </remarks>
    private async Task<List<PendingLine>> TrialConversionLinesAsync(int clientId, int serviceId, CancellationToken ct)
    {
        var service = await _bus.GetTrialConversionServiceAsync(serviceId, ct);
        if (service is null || service.ClientId != clientId)
        {
            return [];
        }

        if (service.EndsAtPeriodEnd())
        {
            _logger.LogInformation(
                "Trial service {ServiceId} not invoiced for its conversion: it is set to end.", service.Id);
            return [];
        }

        var products = await _bus.GetRequiredProductSummariesByIdAsync([service.ProductId], ct);
        return await ServiceLineAsync(service, products[service.ProductId], ct) is { } line ? [line] : [];
    }

    /// <summary>
    /// The line billing a service's next period, shared by the renewal sweep and the trial conversion; the caller has
    /// already left out a service set to end at the end of its period.
    /// </summary>
    /// <param name="service">The service, with the start of the period to bill.</param>
    /// <param name="product">The product the service was ordered from.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The line, or <see langword="null"/> for a negative price (logged) or a period already invoiced.</returns>
    private async Task<PendingLine?> ServiceLineAsync(RenewableServiceDto service, ProductSummaryDto product, CancellationToken ct)
    {
        if (service.RecurringAmount < 0)
        {
            // A bad price on one service must not stop the client's other renewals; staff fix
            // the amount and the next run raises it.
            _logger.LogWarning(
                "Service {ServiceId} has a negative recurring amount {Amount}; not invoiced.", service.Id, service.RecurringAmount);
            return null;
        }

        var start = service.NextRenewalAt;
        if (await IsServiceInvoicedAsync(service.Id, start, ct))
        {
            return null;
        }

        // The line keeps what the product is now, so a fulfilment plugin told about the paid renewal
        // delivers what is sold today, not what the catalogue held when the service was first ordered.
        var end = RenewalPeriod.EndOf(start, service.BillingCycle, service.AnchorDay);
        var snapshot = product.Fulfilment.ToSnapshot(service.BillingCycle);
        var optionLines = PricedOptions(service);
        var baseAmount = service.RecurringAmount - optionLines.Sum(o => o.RecurringAmount);
        return new PendingLine(
            start,
            inv =>
            {
                inv.AddServiceRenewal($"Renewal: {product.Name}", baseAmount, service.Id, start, end, snapshot);

                // Plain lines tied to the service, not renewal lines: the period is applied once, by the base line.
                foreach (var option in optionLines)
                {
                    inv.AddItem(DescribeOption(product.Name, option), option.RecurringAmount, 1, service.Id);
                }
            });
    }

    /// <summary>The client's domains due a renewal line, priced from their TLD.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="now">The moment of this run.</param>
    /// <param name="settings">Lead time and reminder days (the alert checkpoints).</param>
    /// <param name="payer">The currency the invoice is issued in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lines to raise.</returns>
    private async Task<List<PendingLine>> DueDomainLinesAsync(
        int clientId, DateTimeOffset now, RenewalSettings settings, Currency payer, CancellationToken ct)
    {
        var horizon = now.AddDays(settings.InvoiceDaysBefore);
        var domains = await _bus.GetRenewableDomainsAsync(clientId, horizon, ct);

        var result = new List<PendingLine>();
        foreach (var domain in domains)
        {
            var start = domain.ExpiresAt;
            if (await IsDomainInvoicedAsync(domain.Id, start, ct))
            {
                continue;
            }

            if (await HasOpenRenewOrderAsync(clientId, domain.Name, ct))
            {
                // A client renew order released this domain's auto-renewal line; its own invoice
                // line carries no domain id or period, so without this the next run bills the same
                // year again. Once the order is fulfilled the expiry moves and this run resumes.
                _logger.LogInformation(
                    "Domain {DomainId} ({Name}) not invoiced: an open renew order is already billing it.", domain.Id, domain.Name);
                continue;
            }

            var years = Math.Max(1, domain.RegistrationPeriod);
            var (price, reason) = await RenewPriceAsync(domain, years, payer, ct);
            if (price is not > 0)
            {
                // Never a zero domain line: a zero invoice is auto-paid, and that would renew at
                // the registrar for free. Staff price the TLD; the next run raises it.
                _logger.LogWarning("Domain {DomainId} ({Name}) not invoiced: {Reason}", domain.Id, domain.Name, reason);

                if (IsAlertCheckpoint(domain.ExpiresAt, now, settings))
                {
                    await _bus.PublishAsync(new DomainRenewalFailedEvent(domain.Id, clientId, domain.Name, 0,
                        $"{reason}; no renewal invoice was raised.")
                    {
                        OccurredAt = now,
                    });
                }

                continue;
            }

            var end = RenewalPeriod.EndOfYears(start, years);
            result.Add(new PendingLine(start, inv => inv.AddDomainRenewal($"Domain renewal: {domain.Name} ({years}y)", price.Value, domain.Id, start, end)));
        }

        return result;
    }

    /// <summary>
    /// Whether this run mails staff about an unpriceable domain: only on the checkpoint days,
    /// the lead time, each reminder day, and expiry day, counted as whole days left. Stateless, so
    /// a domain already inside the window at go-live, after a lead-time change, an import or a missed
    /// run still reaches a later checkpoint, while staff get a handful of mails rather than a daily one.
    /// The Warning log is the record on every other run.
    /// </summary>
    /// <param name="expiresAt">The domain's expiry.</param>
    /// <param name="now">The moment of this run.</param>
    /// <param name="settings">Lead time and reminder days.</param>
    /// <returns><see langword="true"/> when the alert is sent this run.</returns>
    private static bool IsAlertCheckpoint(DateTimeOffset expiresAt, DateTimeOffset now, RenewalSettings settings)
    {
        var daysLeft = (int)Math.Ceiling((expiresAt - now).TotalDays);
        return daysLeft == 0 || daysLeft == settings.InvoiceDaysBefore || settings.ReminderDays.Contains(daysLeft);
    }

    /// <summary>
    /// Whether the service already has a renewal line that blocks a new one: any line on a
    /// still-open invoice (so an edited renewal date cannot raise a second bill), any not-yet-applied
    /// line on a paid invoice (same reason: that term is paid, its extension pending), or a line for
    /// this exact period on any invoice except a cancelled one.
    /// </summary>
    /// <param name="serviceId">The service.</param>
    /// <param name="start">The period about to be invoiced.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a new line must not be raised.</returns>
    private Task<bool> IsServiceInvoicedAsync(int serviceId, DateTimeOffset start, CancellationToken ct) =>
        _context.Invoices.AnyAsync(
            i => i.Status != InvoiceStatus.Cancelled
                 && i.Items.Any(
                     l => l.ClientServiceId == serviceId
                          && l.RenewalPeriodStart != null
                          && (OpenStatuses.Contains(i.Status)
                              || (Invoice.PaidStatuses.Contains(i.Status) && l.RenewalAppliedAt == null)
                              || l.RenewalPeriodStart == start)),
            ct);

    /// <summary>The domain counterpart of <see cref="IsServiceInvoicedAsync"/>, keyed on <c>(RegisteredDomainId, ExpiresAt)</c>.</summary>
    /// <param name="domainId">The domain.</param>
    /// <param name="start">The period about to be invoiced (the current expiry).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a new line must not be raised.</returns>
    private Task<bool> IsDomainInvoicedAsync(int domainId, DateTimeOffset start, CancellationToken ct) =>
        _context.Invoices.AnyAsync(
            i => i.Status != InvoiceStatus.Cancelled
                 && i.Items.Any(
                     l => l.RegisteredDomainId == domainId
                          && l.RenewalPeriodStart != null
                          && (OpenStatuses.Contains(i.Status)
                              || (Invoice.PaidStatuses.Contains(i.Status) && l.RenewalAppliedAt == null)
                              || l.RenewalPeriodStart == start)),
            ct);

    /// <summary>
    /// Whether the client has a renew order for <paramref name="domainName"/> that still bills it: an
    /// order still Pending (not fulfilled, not cancelled, not fraud) carrying a renew line for the name,
    /// whose invoice is open, or paid with fulfillment not run yet, the registrar renewal pending.
    /// A fulfilled order is Active, a cancelled one Cancelled, and neither blocks.
    /// </summary>
    /// <param name="clientId">The client.</param>
    /// <param name="domainName">The domain name, as the order line carries it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the auto-renewal must not raise a line.</returns>
    private async Task<bool> HasOpenRenewOrderAsync(int clientId, string domainName, CancellationToken ct)
    {
        // The orders are the Orders module's; their invoices' statuses are this module's.
        var orders = await _bus.InvokeAsync<Result<IReadOnlyList<int>>>(
            new ListPendingDomainRenewOrderInvoicesQuery(clientId, domainName), ct);
        var invoiceIds = orders.Value ?? [];
        if (invoiceIds.Count == 0)
        {
            return false;
        }

        return await _context.Invoices.AnyAsync(
            i => invoiceIds.Contains(i.Id) && RenewOrderBlockingStatuses.Contains(i.Status), ct);
    }

    /// <summary>The TLD's renew price for <paramref name="years"/>, in the payer currency.</summary>
    /// <param name="domain">The domain being renewed, whose TLD sets the price.</param>
    /// <param name="years">The period.</param>
    /// <param name="payer">The invoice currency.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The price, or <see langword="null"/> with the reason staff are told: no TLD configuration or
    /// renew price for the period, or no currency row to convert the sell price with.
    /// </returns>
    private async Task<RenewPriceQuote> RenewPriceAsync(RenewableDomainDto domain, int years, Currency payer, CancellationToken ct)
    {
        var noPrice = $"No renew price for {years} year(s) in the TLD configuration";

        // The TLD's sell price is the Domains module's; converting it into the invoice currency is billing's.
        var configured = await _bus.InvokeAsync<Result<TldRenewPriceDto>>(new GetTldRenewPriceQuery(domain.Name, years), ct);
        if (configured.Value is not { SellPrice: { } sell } tld)
        {
            return new RenewPriceQuote(null, noPrice);
        }

        var from = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Code == tld.SellCurrency, ct);
        if (from is null)
        {
            return new RenewPriceQuote(null, $"No exchange rate for {tld.SellCurrency}\u2192{payer.Code}");
        }

        var price = from.ConvertTo(sell, payer);
        return price > 0 ? new RenewPriceQuote(price, string.Empty) : new RenewPriceQuote(null, noPrice);
    }
}
