using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Billing.Commands.CompleteGatewayPayment;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Billing.Commands.ReadGatewayOrder;

/// <summary>
/// Handles <see cref="ReadGatewayOrderCommand"/>: the read a payment plugin's callback asked for. Nothing here decides a
/// payment. An order that is not settled yet goes through <see cref="CompleteGatewayPaymentCommand"/>, the one settlement
/// path of the return page, the completion routes and the reconciliation job, so the amount, currency and reference checks,
/// the credit surplus, the saved method and the fulfilment stay in one place and a repeat settles once. An invoice that
/// was already settled through the plugin is only watched for a reversal.
/// </summary>
/// <remarks>
/// The callback is only a hint: what is recorded comes from the plugin's own status read. When that read answers
/// <see cref="GatewayPaymentState.Reversed"/> (the payment failed after confirmation or was charged back) and the invoice is
/// plainly Paid (<see cref="Invoice.CanReverseGatewayPayment(string, IReadOnlyCollection{string}, DateTimeOffset, bool)"/>), the reversal is recorded on the invoice and the ledger and
/// the invoice is reopened, once: the same save clears the gateway session, so a repeated callback finds no invoice and the
/// reconciler no session. Any other "no longer paid" answer (<see cref="GatewayPaymentState.Declined"/>, which the contract
/// also uses for a refund, or a reversal of an invoice already refunded or credited in part) changes nothing, because the
/// host cannot tell what happened. Either way staff are told once per session through
/// <see cref="GatewayPaymentReversedEvent"/>, and only when the invoice shows no refund through that gateway
/// (<see cref="Invoice.ShowsRefundThrough"/>).
/// </remarks>
public sealed class ReadGatewayOrderHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the payment plugin that is asked for the status of a settled order.</summary>
    private readonly IPaymentPluginResolver _pluginResolver;

    /// <summary>Wolverine message bus, which runs the settlement and publishes the staff alert.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Settles the refunds of the order that the plugin accepted but had not paid out.</summary>
    private readonly PendingGatewayRefundSettler _pendingRefunds;

    /// <summary>The clock the moment of the alert is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<ReadGatewayOrderHandler> _logger;

    /// <summary>Takes the part of a reversed payment that had gone to the balance back off it.</summary>
    private readonly IClientCredit _clientCredit;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="pluginResolver">Resolves the payment plugin that is asked for the status of a settled order.</param>
    /// <param name="bus">Wolverine message bus.</param>
    /// <param name="pendingRefunds">Settles the refunds of the order that the plugin accepted but had not paid out.</param>
    /// <param name="clock">The clock the moment of the alert is read from.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="clientCredit">Takes the part of a reversed payment that had gone to the balance back off it.</param>
    public ReadGatewayOrderHandler(
        IHostpanelDbContext context,
        IPaymentPluginResolver pluginResolver,
        IMessageBus bus,
        PendingGatewayRefundSettler pendingRefunds,
        IClock clock,
        ILogger<ReadGatewayOrderHandler> logger,
        IClientCredit clientCredit)
    {
        _context = context;
        _pluginResolver = pluginResolver;
        _bus = bus;
        _pendingRefunds = pendingRefunds;
        _clock = clock;
        _logger = logger;
        _clientCredit = clientCredit;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The read command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success when the order is unknown, belongs to another plugin, was replaced by a newer attempt, or was read (whatever
    /// the gateway answered); otherwise the failure the settlement path gave, for the caller's log.
    /// </returns>
    public async Task<Result> HandleAsync(ReadGatewayOrderCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        // A refund of the order the plugin accepted but had not paid out may have finished: the plugin is asked again (only
        // its own refunds, by the binding's id), before the invoice is read, so a payout recorded now is part of it.
        await SettlePendingRefundsAsync(cmd.PluginId, cmd.GatewayOrderId, ct);

        // Owned by the plugin that asked, by the binding's id: an order of another plugin, an unknown order and a session
        // that a newer attempt replaced all find nothing, and none of them is told apart to the sender. Payments are loaded
        // because the settled branch asks the invoice what was paid and refunded through the plugin.
        var invoice = await _context.Invoices
            .Include(i => i.Transactions)
            .Where(i => i.GatewayModule == cmd.PluginId && i.GatewayOrderId == cmd.GatewayOrderId)
            .OrderByDescending(i => i.Id)
            .FirstOrDefaultAsync(ct);
        if (invoice is null)
        {
            _logger.LogDebug("Plugin {PluginId} asked for a gateway order that no invoice holds; ignored.", cmd.PluginId);
            return Result.Success();
        }

        if (invoice.IsSettled && invoice.WasPaidThrough(cmd.PluginId))
        {
            await NotifyReversalAsync(invoice, cmd.PluginId, ct);
            return Result.Success();
        }

        var completed = await _bus.InvokeAsync<Result<GatewayCompletionDto>>(new CompleteGatewayPaymentCommand(invoice.Id), ct);
        return completed.IsSuccess ? Result.Success() : Result.FailureCode(completed.ErrorCode!);
    }

    /// <summary>
    /// Settles the pending refunds of one order. A failure is logged and left to the scheduled pass, so it never stops the
    /// payment read that follows.
    /// </summary>
    /// <param name="module">The plugin id that asked.</param>
    /// <param name="gatewayOrderId">The gateway-side order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once each pending refund of the order was asked about.</returns>
    private async Task SettlePendingRefundsAsync(string module, string gatewayOrderId, CancellationToken ct)
    {
        try
        {
            await _pendingRefunds.SettleOrderAsync(module, gatewayOrderId, ct);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            _context.DetachAll();
            _logger.LogWarning(ex, "Settling the pending refunds of an order of plugin {PluginId} failed; the scheduled pass retries.", module);
        }
    }

    /// <summary>
    /// Asks the gateway once whether an invoice settled through it still shows as paid and, when the answer is that it does
    /// not and the invoice explains it by no refund of its own, either reverses the payment and reopens the invoice (a
    /// confirmed <see cref="GatewayPaymentState.Reversed"/> on a plainly Paid invoice) or only marks the session, and tells
    /// staff once. The change is saved first and the alert published after, like the other gateway alerts: a failed save
    /// repeats the step on the next read, and once saved a replay finds the cleared session or the mark and does nothing.
    /// A crash between the save and the publish loses the alert; it is never sent a second time.
    /// </summary>
    /// <param name="invoice">The invoice settled through the plugin (tracked, payments loaded).</param>
    /// <param name="module">The plugin id of the session that took the money.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the mark is saved and the alert published, or the read found nothing to report.</returns>
    private async Task NotifyReversalAsync(Invoice invoice, string module, CancellationToken ct)
    {
        var now = _clock.UtcNow;

        // Known without the gateway, so the host's own refund never costs a call to it. A session staff were already told
        // about is still read: a later, confirmed reversal of a plainly Paid invoice must still reopen it.
        if (invoice.ShowsRefundThrough(module, now))
        {
            return;
        }

        // A refund handed off to the gateway and still waiting for its payout is not on the invoice; while one is open the host
        // cannot tell its own refund from the gateway's reversal, so staff are told and nothing is reversed.
        var hasPendingRefund = await _context.HasPendingGatewayRefundAsync(invoice.Id, ct);
        var reversible = invoice.CanReverseGatewayPayment(module, now, hasPendingRefund);
        if (!reversible && invoice.GatewayReversalNotifiedAt is not null)
        {
            return;
        }

        var plugin = await _pluginResolver.ResolveAsync(module, ct);
        if (plugin is null || invoice.GatewayOrderId is null)
        {
            return;
        }

        var orderId = invoice.GatewayOrderId;
        var status = await plugin.GetStatusAsync(orderId, ct);

        // Only the payment of the session whose status was read is reversed: other sessions of the same gateway that paid
        // part of the invoice keep theirs. Its payments are recorded under its order id or a transaction id of its own.
        var sessionReferences = SessionReferences(orderId, status, invoice.GatewayTransactionId);

        // The session holds nothing on the invoice any more (its payment was already reversed, or it never paid): whatever
        // the gateway now says of it takes no money from the invoice, so there is nothing to reverse and nothing to tell.
        if (!invoice.HoldsGatewaySessionPayment(module, sessionReferences))
        {
            return;
        }

        var reopen = reversible
            && status.State == GatewayPaymentState.Reversed
            && invoice.CanReverseGatewayPayment(module, sessionReferences, now, hasPendingRefund);
        if (!reopen && (status.State is not (GatewayPaymentState.Declined or GatewayPaymentState.Reversed)
            || invoice.GatewayReversalNotifiedAt is not null))
        {
            return;
        }

        var surplusRecovery = default(GatewaySurplusRecovery);
        if (reopen)
        {
            // The invoice takes back only what the session applied to it; the session's part beyond the invoice went to the
            // balance and is taken back from there, in the same save.
            var ledger = invoice.ReverseGatewayPayment(module, sessionReferences, now, hasPendingRefund);
            _context.Transactions.Add(ledger);
            surplusRecovery = await TakeBackSurplusAsync(invoice, module, sessionReferences, ledger.TransactionId, ct);
            _logger.LogWarning(
                "Invoice {InvoiceId} was settled through {Module}, and the gateway confirms the payment was reversed ({Raw}); the payment is reversed and the invoice reopened.",
                invoice.Id, module, status.RawStatus);
        }
        else
        {
            invoice.MarkGatewayReversalNotified(now);
            _logger.LogWarning(
                "Invoice {InvoiceId} was settled through {Module}, but the gateway now reports the payment as {State} ({Raw}); staff are told, nothing is changed.",
                invoice.Id, module, status.State, status.RawStatus);
        }

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            // Another writer changed the invoice first (a refund being recorded, most likely). Nothing was saved, so the next
            // read of this order looks again against the invoice as it now stands; a reversal is never recorded twice.
            _context.DetachAll();
            _logger.LogInformation(
                "Invoice {InvoiceId} changed while a reversed payment was being handled; the next read looks again.",
                invoice.Id);
            return;
        }

        await _bus.PublishAsync(new GatewayPaymentReversedEvent(invoice.Id, invoice.ClientId, module)
        {
            OccurredAt = now,
            InvoiceReopened = reopen,
        });

        // Logged and published only once the reversal is saved: a lost save repeats the whole step on the next read.
        if (surplusRecovery.HasShortfall)
        {
            _logger.LogCritical(
                "Invoice {InvoiceId}: the reversed payment through {Module} had put money on the client's balance beyond the invoice; {Shortfall} {Currency} of it could not be taken back because the balance no longer holds it. Staff must settle it with the client.",
                invoice.Id, module, surplusRecovery.Shortfall, invoice.Currency);
            await _bus.PublishAsync(new GatewayReversalSurplusShortfallEvent(
                invoice.Id, invoice.ClientId, module, invoice.Currency, surplusRecovery.FromCredit, surplusRecovery.Shortfall)
            {
                OccurredAt = now,
            });
        }
    }

    /// <summary>
    /// Takes the part of a reversed session's charge that had gone to the client's balance as a surplus back off the balance,
    /// staged for the caller's save. The surplus is found by the session's references on the credit history, less any of it
    /// already taken back. What the balance no longer holds is a shortfall, which the caller reports to staff after the save.
    /// </summary>
    /// <param name="invoice">The invoice whose session was reversed (tracked).</param>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="sessionReferences">The references the session's payment and its surplus are recorded under.</param>
    /// <param name="reference">The reference the reversal is recorded under; the taken-back credit carries it too.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What came off the balance and what it could not cover; both zero when the session left no surplus.</returns>
    private async Task<GatewaySurplusRecovery> TakeBackSurplusAsync(
        Invoice invoice, string module, string[] sessionReferences, string reference, CancellationToken ct)
    {
        var surplus = await _context.Transactions
            .AsNoTracking()
            .Where(t => t.InvoiceId == invoice.Id
                && t.ClientId == invoice.ClientId
                && (t.CreditMovement == CreditMovementType.PaymentSurplus
                    || t.CreditMovement == CreditMovementType.PaymentSurplusReversed)
                && sessionReferences.Contains(t.TransactionId))
            .SumAsync(t => t.CreditChange ?? 0m, ct);
        if (surplus <= 0m)
        {
            return default;
        }

        var balance = await _context.Clients
            .Where(c => c.Id == invoice.ClientId)
            .Select(c => (decimal?)c.CreditBalance)
            .FirstOrDefaultAsync(ct);
        var recovery = GatewaySurplusRecovery.Plan(surplus, balance ?? 0m);
        if (recovery.FromCredit > 0m)
        {
            var taken = await _clientCredit.DeductAsync(
                new ClientCreditChange(
                    invoice.ClientId,
                    recovery.FromCredit,
                    CreditMovementType.PaymentSurplusReversed,
                    invoice.Id,
                    Reference: reference),
                ct);
            if (taken.IsFailure)
            {
                // The client is gone or the balance moved under the read above: nothing was staged, so all of it is short.
                recovery = new GatewaySurplusRecovery(0m, surplus);
            }
        }

        return recovery;
    }

    /// <summary>
    /// The references the payments of one gateway session can be recorded under: the session's order id, the transaction id
    /// the gateway reports for it now, and the reference of the payment that settled the invoice. The invoice keeps the
    /// session that settled it, so that reference is this session's own payment; a gateway that reports no transaction id
    /// with a reversal is still matched to the payment it took. Payments of other sessions are recorded under their own
    /// references and never match.
    /// </summary>
    /// <param name="orderId">The gateway's id of the session that was read.</param>
    /// <param name="status">The gateway's status of that session.</param>
    /// <param name="settledReference">The reference of the payment that settled the invoice, or <see langword="null"/>.</param>
    /// <returns>The session's distinct, non-blank references (trimmed, as they were recorded).</returns>
    private static string[] SessionReferences(string orderId, GatewayPaymentStatus status, string? settledReference) =>
        new[] { orderId, status.TransactionId, settledReference }
            .Where(reference => !string.IsNullOrWhiteSpace(reference))
            .Select(reference => reference!.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
}
