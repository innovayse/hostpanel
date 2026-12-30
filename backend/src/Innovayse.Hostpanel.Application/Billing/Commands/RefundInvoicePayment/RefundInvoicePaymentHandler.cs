using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Billing.Commands.RefundInvoicePayment;

/// <summary>
/// Refunds all or part of what a paid invoice took and writes the client ledger row with it. A
/// Gateway refund goes back through the hosted-gateway plugin of the invoice's session.
/// </summary>
/// <remarks>
/// Every refund changes the invoice row (<see cref="Invoice.RefundStartedAt"/>), so two refunds
/// racing on one invoice cannot both pass <see cref="Invoice.RefundableAmount"/>: the later save
/// fails the row's concurrency check and answers 409. A Gateway refund saves that claim
/// (<see cref="Invoice.BeginRefund"/>) before it calls the gateway, so the race is lost before any
/// money moves: the loser either fails the claim save or finds the claim held and answers
/// <c>INVOICE_REFUND_CONFLICT</c>. Whatever the gateway did return is recorded afterwards, even when
/// a later part was refused or threw.
/// <para>
/// Before the claim, every enabled fulfilment plugin is asked how much may be refunded
/// (<see cref="RefundAdviser"/>): the refund is reduced to the smallest answer with the plugin's reason
/// added to the notes, refused when an answer is zero, and refused when a plugin cannot answer.
/// </para>
/// <para>
/// Once the claim is saved, the gateway calls and the recording run on
/// <see cref="CancellationToken.None"/>: a caller that disconnects must not abandon a refund whose
/// money has already moved (the request token is used only up to and including the claim save, and for Manual and
/// CreditBalance refunds, which move no gateway money). A recording save that fails (another writer touched the invoice, a
/// transient database error) is retried on a freshly loaded invoice, so a refund the gateway issued
/// is never left off the ledger.
/// </para>
/// <para>
/// When a refund dies between the gateway and the ledger, its claim stays until
/// <see cref="Invoice.RefundClaimLease"/> runs out, so no blind retry returns the money twice. The claim also holds the
/// refund's id (<see cref="Invoice.PendingRefundId"/>), saved before the gateway is called and sent to the plugin in a
/// <see cref="RefundInstruction"/>; a retry of the same amount after the lease reuses it, so a plugin that passes it on as
/// the gateway's idempotency key cannot refund twice. The instruction also carries what is already refunded through the
/// gateway order, on the ledger or still waiting for its payout (<see cref="RefundInstruction.AlreadyRefundedMinor"/>). Both
/// amounts are in the currency the session charged: a session converted at payment (<see cref="GatewayChargeQuote"/>) is
/// refunded its proportional share of the charge, and one whose quote cannot be applied unambiguously is refused. A gateway without an
/// idempotency key can tell a retry from a new partial refund, and the transaction id the plugin reported when the payment
/// became paid (<see cref="RefundInstruction.TransactionId"/>), read from the ledger, <see langword="null"/> when the host
/// holds only the order id.
/// </para>
/// <para>
/// A plugin with <see cref="IPaymentRefundStatePlugin"/> may answer that the refund is pending (the payee claims it later,
/// or the payout is queued). Nothing is recorded on the ledger then: a <see cref="PendingGatewayRefund"/> reserves the
/// amount and the claim is released in the same save, and <see cref="PendingGatewayRefundSettler"/> records the refund once
/// the plugin says it was paid out. Every other plugin is called through <c>RefundAsync</c> exactly as before.
/// </para>
/// </remarks>
public sealed class RefundInvoicePaymentHandler
{
    /// <summary>How many times the save that records gateway refunds is tried before it gives up.</summary>
    private const int MaxRecordAttempts = 3;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the hosted-gateway payment plugin that processed the original payment.</summary>
    private readonly IPaymentPluginResolver _pluginResolver;

    /// <summary>Puts a CreditBalance refund on the client's balance, and takes a refunded top-up off it, in the same save as the ledger row.</summary>
    private readonly IClientCredit _clientCredit;

    /// <summary>Asks the enabled fulfilment plugins to cap the refund before any money moves.</summary>
    private readonly RefundAdviser _adviser;

    /// <summary>Records a refund the plugin answered as pending, once per refund id.</summary>
    private readonly PendingGatewayRefundSettler _pendingRefunds;

    /// <summary>The clock every moment in this handler is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger; records a gateway call that threw instead of answering.</summary>
    private readonly ILogger<RefundInvoicePaymentHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="pluginResolver">Resolves the hosted-gateway plugin for the invoice's gateway.</param>
    /// <param name="clientCredit">Puts a CreditBalance refund on the client's balance in the same save as the ledger row.</param>
    /// <param name="adviser">Asks the enabled fulfilment plugins to cap the refund before any money moves.</param>
    /// <param name="pendingRefunds">Records a refund the plugin answered as pending, once per refund id.</param>
    /// <param name="clock">The clock the current moment is read from.</param>
    /// <param name="logger">Structured logger.</param>
    public RefundInvoicePaymentHandler(
        IHostpanelDbContext context,
        IPaymentPluginResolver pluginResolver,
        IClientCredit clientCredit,
        RefundAdviser adviser,
        PendingGatewayRefundSettler pendingRefunds,
        IClock clock,
        ILogger<RefundInvoicePaymentHandler> logger)
    {
        _context = context;
        _pluginResolver = pluginResolver;
        _clientCredit = clientCredit;
        _adviser = adviser;
        _pendingRefunds = pendingRefunds;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Handles <see cref="RefundInvoicePaymentCommand"/>.</summary>
    /// <param name="cmd">The refund command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success with the refund it made, or <c>INVOICE_NOT_FOUND</c>; <c>INVOICE_NOT_PAID</c> when the invoice is not Paid or
    /// PartiallyRefunded;
    /// <c>INVOICE_REFUND_CONFLICT</c> when another refund of the invoice is still waiting for its
    /// gateway; <c>INVOICE_REFUND_EXCEEDS_PAID</c> when the amount is more than is still refundable,
    /// or more than the hosted gateway's payments still hold; <c>CLIENT_NOT_FOUND</c>
    /// when a CreditBalance refund has no client to credit; <c>INVOICE_TOP_UP_REFUND_MANUAL_ONLY</c> when a credit top-up is refunded any
    /// way but by hand; <c>CLIENT_CREDIT_INSUFFICIENT</c> when the client has already spent the credit a top-up put on the balance; <c>INVOICE_NOT_GATEWAY_PAID</c> when a
    /// Gateway refund is asked for money no gateway took; <c>GATEWAY_REFUND_REFUSED</c> when the hosted gateway fails it;
    /// <c>GATEWAY_REFUND_CONVERSION_AMBIGUOUS</c> when the session charged another currency and the refund cannot be converted
    /// into it unambiguously; or
    /// <c>PAYMENT_PLUGIN_NOT_CONFIGURED</c> when the session's plugin is gone; <c>REFUND_ADVICE_UNAVAILABLE</c> when an
    /// enabled fulfilment plugin could not say how much may be refunded, <c>REFUND_BLOCKED_BY_PLUGIN</c> when one allows
    /// none, or <c>REFUND_ABOVE_PLUGIN_LIMIT</c> when one allows less than an exact amount. A refund that lost
    /// the race for the invoice row surfaces as the concurrency conflict (409).
    /// </returns>
    public async Task<Result<RefundReceipt>> HandleAsync(RefundInvoicePaymentCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var invoice = await _context.Invoices
            .Include(i => i.Items)
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == cmd.InvoiceId, ct);
        if (invoice is null)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_NOT_FOUND);
        }

        // Checked before any money moves; the domain repeats them when the refund is recorded.
        if (!invoice.IsPaid)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_NOT_PAID);
        }

        // A top-up is money the client put on their balance, refunded by staff by hand: a gateway refund or a refund back to the
        // balance would send the same money twice, so both are refused before anything is claimed.
        if (invoice.IsCreditTopUp && cmd.RefundType != RefundType.Manual)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_TOP_UP_REFUND_MANUAL_ONLY);
        }

        var now = _clock.UtcNow;
        if (invoice.IsRefundInFlight(now))
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_REFUND_CONFLICT);
        }

        // A gateway refund still waiting for its payout holds its amount, so the same money is never refunded twice.
        var reserved = await _context.ReservedByPendingRefundsAsync(invoice.Id, module: null, ct);
        if (cmd.Amount > invoice.RefundableAmount - reserved)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_REFUND_EXCEEDS_PAID);
        }

        // Asked before any money moves or the invoice is claimed: a plugin may cap the amount, and one that
        // cannot answer refuses the refund. The automatic refund of a failed order arrives here as well.
        var advised = await _adviser.AdviseAsync(invoice, cmd.Amount, reserved, cmd.Notes, ct);
        if (advised.IsFailure)
        {
            return Result<RefundReceipt>.FailureCode(advised.ErrorCode!);
        }

        var amount = advised.Value!.Amount;
        if (cmd.ExactAmount && amount < cmd.Amount)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.REFUND_ABOVE_PLUGIN_LIMIT);
        }

        var notes = advised.Value.Notes;

        var toCreditBalance = cmd.RefundType == RefundType.CreditBalance;
        var refunds = new List<RefundOutcome>();
        switch (cmd.RefundType)
        {
            case RefundType.Manual:
                // RefundInvoicePaymentValidator requires a non-empty Gateway and RefundTransactionId
                // whenever RefundType is Manual, so neither is null on this branch.
                refunds.Add(new RefundOutcome(cmd.Gateway!, cmd.RefundTransactionId!, amount));
                break;

            case RefundType.CreditBalance:
                refunds.Add(new RefundOutcome(
                    PaymentMethodNames.CreditBalance, $"credit-refund-{invoice.Id}-{now.Ticks}", amount));
                break;

            default:
                // A gateway that returned nothing leaves nothing to record: the refund is pending, or it was refused. A refusal's
                // claim is kept on purpose: the plugin reports a refusal and a fault alike by throwing, so the outcome is unknown
                // and the claim (with its refund id) waits out its lease.
                var gatewayOutcome = await RefundAtGatewayAsync(invoice, amount, now, notes, refunds, ct);
                if (refunds.Count > 0)
                {
                    await RecordGatewayRefundsAsync(invoice, refunds, now, notes);
                }

                return gatewayOutcome;
        }

        // A Manual or CreditBalance refund moves no gateway money, so it is recorded on the caller's token.
        var ledgerRows = new List<Transaction>();
        foreach (var refund in refunds)
        {
            var ledgerRow = invoice.AddRefund(
                now, refund.Gateway, refund.Reference, refund.Amount, 0m, notes, addedToCredit: toCreditBalance,
                source: TransactionSource.Manual);
            _context.Transactions.Add(ledgerRow);
            ledgerRows.Add(ledgerRow);
        }

        // The refund goes back to the payer, so the credit the top-up put on the balance comes off it in the same save. A client
        // who has already spent it leaves the balance short and the refund is refused whole, nothing recorded.
        if (invoice.IsCreditTopUp)
        {
            var taken = await _clientCredit.DeductAsync(
                new ClientCreditChange(invoice.ClientId, amount, CreditMovementType.TopUpRefunded, invoice.Id, Entry: ledgerRows[0]), ct);
            if (taken.IsFailure)
            {
                return Result<RefundReceipt>.FailureCode(taken.ErrorCode!);
            }
        }

        if (toCreditBalance)
        {
            var credited = await _clientCredit.AddAsync(
                new ClientCreditChange(invoice.ClientId, amount, CreditMovementType.RefundToCredit, invoice.Id, Entry: ledgerRows[0]), ct);
            if (credited.IsFailure)
            {
                return Result<RefundReceipt>.FailureCode(credited.ErrorCode!);
            }
        }

        await _context.SaveChangesAsync(ct);
        return Result.Success(new RefundReceipt(refunds[0].Reference));
    }

    /// <summary>
    /// Sends the refund back through whatever took the money, once every check that needs no
    /// gateway has passed and the invoice has been claimed for it.
    /// </summary>
    /// <param name="invoice">The paid invoice.</param>
    /// <param name="amount">The amount to refund, in the invoice currency.</param>
    /// <param name="now">The moment the refund begins; its claim and its parts carry it.</param>
    /// <param name="notes">The operator's notes, kept with a refund that is paid out later.</param>
    /// <param name="refunded">Receives every refund the gateway issued, to be recorded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund once the whole amount is refunded or handed to a pending record, or the refusal code.</returns>
    private async Task<Result<RefundReceipt>> RefundAtGatewayAsync(
        Invoice invoice, decimal amount, DateTimeOffset now, string? notes, List<RefundOutcome> refunded, CancellationToken ct)
    {
        // The stored hosted-gateway session took the money only when a payment was recorded through
        // it; a session kept after another path settled the invoice took none of it.
        if (invoice is { GatewayModule: { } module, GatewayOrderId: { } orderId } && invoice.WasPaidThrough(module))
        {
            return await RefundAtHostedGatewayAsync(invoice, module, orderId, amount, now, notes, refunded, ct);
        }

        // No other path takes gateway money: a payment that no hosted-gateway session recorded is
        // not refundable through a gateway (a manual refund records it instead).
        return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_NOT_GATEWAY_PAID);
    }

    /// <summary>
    /// Refunds through the hosted-gateway plugin that took the money, never more than the payments
    /// recorded through that gateway still hold.
    /// </summary>
    /// <param name="invoice">The paid invoice.</param>
    /// <param name="module">The plugin id of the invoice's kept gateway session.</param>
    /// <param name="gatewayOrderId">The gateway-side order the money was paid on.</param>
    /// <param name="amount">The amount to refund, in the invoice currency.</param>
    /// <param name="now">The moment the refund begins; its claim and its part carry it.</param>
    /// <param name="notes">The operator's notes, kept with a refund that is paid out later.</param>
    /// <param name="refunded">Receives the refund the gateway issued, to be recorded; stays empty for a pending refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund once made or accepted, or the refusal code.</returns>
    private async Task<Result<RefundReceipt>> RefundAtHostedGatewayAsync(
        Invoice invoice,
        string module,
        string gatewayOrderId,
        decimal amount,
        DateTimeOffset now,
        string? notes,
        List<RefundOutcome> refunded,
        CancellationToken ct)
    {
        var plugin = await _pluginResolver.ResolveAsync(module, ct);
        if (plugin is null)
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.PAYMENT_PLUGIN_NOT_CONFIGURED);
        }

        // Money paid another way (a manual part payment, credit) cannot go back through this gateway, nor money a refund
        // through it still waiting for its payout holds.
        if (amount > invoice.RefundableThrough(module) - await _context.ReservedByPendingRefundsAsync(invoice.Id, module, ct))
        {
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.INVOICE_REFUND_EXCEEDS_PAID);
        }

        // Rounded to minor units once: the ledger records exactly this amount in the invoice currency.
        var amountMinor = CurrencyCode.ToMinorUnits(amount, invoice.Currency);
        var refundedAmount = CurrencyCode.FromMinorUnits(amountMinor, invoice.Currency);

        // What is already refunded through this gateway order, so a gateway with no idempotency key can tell a retry of this
        // refund from a new partial one: the gateway refunds on the ledger paid back on this order (the source is a property of
        // the ledger row, not of the invoice's own payment line) and the refunds of this order the gateway accepted but has not
        // paid out, or paid out without the invoice recording them. Only this order's refunds count, because the sum is sent
        // in this order's charge currency at this order's rate; a refund of another order of the same gateway is not part of
        // it. A ledger row from before the order was kept carries none and is counted, as it always was. A manual or credit
        // refund moved no gateway money and is left out. Read before the claim: any refund recorded or handed off since the
        // invoice was loaded changed the invoice row, so the claim save fails then.
        var gatewayRefunds = await GatewayLedger(invoice.Id, module, TransactionSource.GatewayRefund)
            .Where(t => t.GatewayOrderId == gatewayOrderId || t.GatewayOrderId == null)
            .Select(t => t.AmountOut)
            .ToListAsync(ct);
        var pendingRefunds = await _context.PendingGatewayRefunds
            .AsNoTracking()
            .Where(PendingGatewayRefund.ReservesAmount)
            .Where(r => r.InvoiceId == invoice.Id
                && r.GatewayModuleId == module
                && r.GatewayOrderId == gatewayOrderId)
            .Select(r => r.Amount)
            .ToListAsync(ct);
        var alreadyRefundedInvoiceMinor = gatewayRefunds.Concat(pendingRefunds)
            .Sum(refundedOut => CurrencyCode.ToMinorUnits(refundedOut, invoice.Currency));

        // The gateway is sent amounts in the currency the session charged. A converted session was charged in its quote's
        // currency, so both amounts are converted in proportion to the quote.
        var gatewayAmounts = await ToGatewayAmountsAsync(invoice, module, gatewayOrderId, alreadyRefundedInvoiceMinor, amountMinor, ct);
        if (gatewayAmounts.IsFailure)
        {
            return Result<RefundReceipt>.FailureCode(gatewayAmounts.ErrorCode!);
        }

        var (gatewayAmountMinor, alreadyRefundedMinor) = gatewayAmounts.Value;

        // The id is saved with the claim, before the gateway is called, and is the gateway's idempotency key: a retry of
        // this refund after a timeout or a crash sends the same id and cannot refund twice.
        var refundId = await ClaimAsync(invoice, now, refundedAmount, ct);

        var transactionId = await ReadPaymentTransactionIdAsync(invoice.Id, module, gatewayOrderId, ct);
        var chargeCurrency = await _context.ChargeCurrencyNumericAsync(module, gatewayOrderId, invoice.Currency, ct);
        var instruction = new RefundInstruction(gatewayOrderId, gatewayAmountMinor, refundId.ToString("N"), alreadyRefundedMinor)
        {
            TransactionId = transactionId,

            // The currency the amounts above are in: the session's charge currency.
            Currency = chargeCurrency,
        };
        string reference;
        try
        {
            // CancellationToken.None on purpose: the claim is saved, so a caller that disconnects must not abandon a refund
            // whose money may already be moving; the claim and its refund id make a later retry safe. A plugin whose refunds
            // can finish later answers a state; every other plugin is called exactly as before.
            if (plugin is IPaymentRefundStatePlugin statePlugin)
            {
                var started = await statePlugin.StartRefundAsync(instruction, CancellationToken.None);
                if (started.State == PaymentRefundState.Pending)
                {
                    var pending = await HandOffPendingRefundAsync(invoice, module, refundId, instruction, refundedAmount, started, now, notes);
                    return Result.Success(new RefundReceipt(pending.GatewayReference, pending.Id));
                }

                if (started.State != PaymentRefundState.Completed)
                {
                    throw new InvalidOperationException($"The plugin answered a refund it was asked to start with {started.State}.");
                }

                reference = started.GatewayReference;
            }
            else
            {
                reference = await plugin.RefundAsync(instruction, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            // A plugin answers a refusal by throwing, and a fault looks the same, so the outcome is
            // unknown: the claim stays until its lease runs out rather than inviting a blind retry.
            _logger.LogError(ex, "Hosted gateway refund of invoice {InvoiceId} through {Module} failed.", invoice.Id, module);
            return Result<RefundReceipt>.FailureCode(HostpanelErrorCodes.GATEWAY_REFUND_REFUSED);
        }

        refunded.Add(new RefundOutcome(module, reference, refundedAmount, gatewayOrderId));
        return Result.Success(new RefundReceipt(reference));
    }

    /// <summary>
    /// Records a refund the plugin accepted but pays out later: a <see cref="PendingGatewayRefund"/> holds its amount as
    /// reserved, and the invoice's claim is released in the same save, so the invoice can be refunded again (within what is
    /// not reserved) and a later refund gets a new id. A repeat of the same refund id finds the record an earlier attempt
    /// saved. The scheduled pass and the plugin's read requests record the refund on the ledger once it is paid out.
    /// </summary>
    /// <param name="invoice">The claimed invoice (tracked).</param>
    /// <param name="module">The plugin id.</param>
    /// <param name="refundId">The refund id the claim was taken with.</param>
    /// <param name="instruction">The instruction the plugin was given.</param>
    /// <param name="amount">The amount refunded, in the invoice currency.</param>
    /// <param name="started">The plugin's pending answer.</param>
    /// <param name="now">The moment the refund began.</param>
    /// <param name="notes">The operator's notes, written to the ledger once the refund completes.</param>
    /// <returns>The saved record.</returns>
    private async Task<PendingGatewayRefund> HandOffPendingRefundAsync(
        Invoice invoice,
        string module,
        Guid refundId,
        RefundInstruction instruction,
        decimal amount,
        PaymentRefundResult started,
        DateTimeOffset now,
        string? notes)
    {
        var pending = await _pendingRefunds.FindOrStageAsync(
            PendingGatewayRefund.Create(
                invoice.Id, module, instruction.GatewayOrderId, instruction.RefundId, amount, instruction.AmountMinor,
                instruction.AlreadyRefundedMinor, instruction.TransactionId, started.GatewayReference,
                PendingGatewayRefundSettler.AcceptableClaimUrl(started), notes, now),
            CancellationToken.None);
        invoice.HandOffGatewayRefund(refundId);

        // Not the caller's token: the gateway accepted the refund. A save that fails leaves the claim and its refund id, so a
        // retry after the lease gets the same answer from the plugin and records it then.
        await _context.SaveChangesAsync(CancellationToken.None);
        _logger.LogInformation(
            "Refund of invoice {InvoiceId} through {Module} is pending at the gateway; its amount is reserved.", invoice.Id, module);
        return pending;
    }

    /// <summary>
    /// Converts a refund and what was already refunded into the minor units of the currency the gateway session charged. A
    /// session opened in the invoice currency has no <see cref="GatewayChargeQuote"/> and is sent the invoice amounts as they
    /// are. A converted session is sent its share of the charge: the cumulative refunded total is converted in proportion
    /// to the quote (<see cref="GatewayChargeQuote.ToChargeMinor"/>), capped at the whole charge, and this refund is the
    /// difference, so the parts of a refunded invoice add up to exactly what was charged.
    /// </summary>
    /// <param name="invoice">The paid invoice.</param>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="gatewayOrderId">The gateway-side order the money was paid on.</param>
    /// <param name="alreadyRefundedMinor">What is already refunded through the gateway, in the invoice currency's minor units.</param>
    /// <param name="amountMinor">This refund, in the invoice currency's minor units.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// This refund and what was already refunded in the charge currency's minor units, or
    /// <c>GATEWAY_REFUND_CONVERSION_AMBIGUOUS</c> when the session's quote does not convert from the invoice currency or the
    /// refund is worth nothing in the charge currency; nothing is guessed.
    /// </returns>
    private async Task<Result<(long AmountMinor, long AlreadyRefundedMinor)>> ToGatewayAmountsAsync(
        Invoice invoice, string module, string gatewayOrderId, long alreadyRefundedMinor, long amountMinor, CancellationToken ct)
    {
        // (module, order id) is unique, so this is the one quote of the session that took the money, if it was converted.
        var quote = await _context.GatewayChargeQuotes
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.GatewayModuleId == module && q.GatewayOrderId == gatewayOrderId, ct);
        if (quote is null)
        {
            return Result<(long AmountMinor, long AlreadyRefundedMinor)>.Success((amountMinor, alreadyRefundedMinor));
        }

        if (!string.Equals(quote.InvoiceCurrency, CurrencyCode.Normalise(invoice.Currency), StringComparison.Ordinal)
            || quote.InvoiceAmountMinor <= 0)
        {
            return Result<(long AmountMinor, long AlreadyRefundedMinor)>.FailureCode(HostpanelErrorCodes.GATEWAY_REFUND_CONVERSION_AMBIGUOUS);
        }

        var alreadyCharge = quote.ToChargeMinor(alreadyRefundedMinor);
        var refundCharge = quote.ToChargeMinor(alreadyRefundedMinor + amountMinor) - alreadyCharge;
        if (refundCharge <= 0)
        {
            return Result<(long AmountMinor, long AlreadyRefundedMinor)>.FailureCode(HostpanelErrorCodes.GATEWAY_REFUND_CONVERSION_AMBIGUOUS);
        }

        return Result<(long AmountMinor, long AlreadyRefundedMinor)>.Success((refundCharge, alreadyCharge));
    }

    /// <summary>
    /// The ledger rows one gateway wrote for an invoice, of one source: the payments it took or the refunds it made. Rows with
    /// no invoice link (money handed back to the balance) are not part of the invoice and never match.
    /// </summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="module">The plugin id the rows were written under.</param>
    /// <param name="source">Whether to read the payments or the refunds.</param>
    /// <returns>The untracked rows, in no order.</returns>
    private IQueryable<Transaction> GatewayLedger(int invoiceId, string module, TransactionSource source)
    {
        return _context.Transactions
            .AsNoTracking()
            .Where(t => t.InvoiceId == invoiceId && t.Source == source && t.PaymentMethod == module);
    }

    /// <summary>
    /// Reads the transaction id the plugin itself reported when the payment became paid, from the newest payment row the
    /// gateway wrote for the invoice, so a refund that needs it does not have to read the order again. The host records the
    /// order id under a payment the plugin gave no transaction id for; that is the SDK's "the host holds none", so it is
    /// answered as <see langword="null"/> and never passed off as an id the plugin reported.
    /// </summary>
    /// <param name="invoiceId">The invoice being refunded.</param>
    /// <param name="module">The plugin id of the invoice's kept gateway session.</param>
    /// <param name="gatewayOrderId">The gateway-side order the money was paid on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plugin's own transaction id, or <see langword="null"/> when the host holds none.</returns>
    private async Task<string?> ReadPaymentTransactionIdAsync(int invoiceId, string module, string gatewayOrderId, CancellationToken ct)
    {
        var reference = await GatewayLedger(invoiceId, module, TransactionSource.GatewayPayment)
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.Id)
            .Select(t => t.TransactionId)
            .FirstOrDefaultAsync(ct);

        return string.IsNullOrEmpty(reference) || reference == gatewayOrderId ? null : reference;
    }

    /// <summary>
    /// Claims the invoice for this refund and saves the claim before any gateway is called. Of two
    /// refunds racing on the invoice the later save fails the row's concurrency check (409), so only
    /// one of them ever moves money.
    /// </summary>
    /// <param name="invoice">The paid invoice.</param>
    /// <param name="now">The moment the refund begins.</param>
    /// <param name="amount">The amount being refunded, in the invoice currency.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stable refund id, saved with the claim.</returns>
    private async Task<Guid> ClaimAsync(Invoice invoice, DateTimeOffset now, decimal amount, CancellationToken ct)
    {
        // The request token is right here: nothing has moved yet, so a caller that gives up simply leaves no claim.
        var refundId = invoice.BeginGatewayRefund(now, amount);
        await _context.SaveChangesAsync(ct);
        return refundId;
    }

    /// <summary>
    /// Records every refund the gateway issued on the invoice and the client ledger. A save that
    /// fails is retried on the invoice as the database now holds it, skipping a part already on it,
    /// because that money has left and the ledger must say so.
    /// </summary>
    /// <param name="invoice">The claimed invoice.</param>
    /// <param name="refunds">The refunds the gateway issued.</param>
    /// <param name="now">The moment the refund began; its parts are recorded under it.</param>
    /// <param name="notes">The operator's notes for the ledger rows.</param>
    /// <returns>A task that completes once every refund is saved.</returns>
    private async Task RecordGatewayRefundsAsync(
        Invoice invoice, IReadOnlyList<RefundOutcome> refunds, DateTimeOffset now, string? notes)
    {
        for (var attempt = 1; ; attempt++)
        {
            foreach (var refund in refunds)
            {
                if (!invoice.Transactions.Any(t => t.Type == InvoiceTransactionType.Refund && t.TransactionId == refund.Reference))
                {
                    _context.Transactions.Add(invoice.AddRefund(
                        now, refund.Gateway, refund.Reference, refund.Amount, 0m, notes, addedToCredit: false,
                        source: TransactionSource.GatewayRefund, gatewayOrderId: refund.GatewayOrderId));
                }
            }

            try
            {
                // Not the caller's token: the money has moved, so the record is written regardless.
                await _context.SaveChangesAsync(CancellationToken.None);
                return;
            }
            catch (Exception ex) when (ex is ConcurrencyConflictException or DbUpdateException)
            {
                if (attempt == MaxRecordAttempts)
                {
                    _logger.LogCritical(
                        ex, "Gateway refunds {References} of invoice {InvoiceId} were issued but could not be recorded.",
                        string.Join(", ", refunds.Select(r => r.Reference)), invoice.Id);
                    throw;
                }

                _logger.LogWarning(
                    ex, "Recording the gateway refunds of invoice {InvoiceId} failed on attempt {Attempt}; retrying on a fresh read.",
                    invoice.Id, attempt);
                _context.DetachAll();
                invoice = await _context.Invoices
                    .Include(i => i.Items)
                    .Include(i => i.Transactions)
                    .FirstAsync(i => i.Id == invoice.Id, CancellationToken.None);

                // The parts are recorded under the claim's moment as the database stored it, which
                // can be coarser than the clock reading the claim was taken at.
                now = invoice.RefundStartedAt ?? now;
            }
        }
    }
}
