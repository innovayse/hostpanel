using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Application.Billing.Extensions;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Orders.Commands.FulfillInvoicedOrder;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;
namespace Innovayse.Hostpanel.Application.Billing.Commands.CompleteGatewayPayment;

/// <summary>
/// Handles <see cref="CompleteGatewayPaymentCommand"/>. Called from the payer's
/// return page and from the reconciliation job: both paths converge here, so
/// idempotency is load-bearing.
/// </summary>
/// <remarks>
/// A paid status that carries the method the gateway stored (the payer asked to save it when the payment was started) binds
/// that method to the client's consent for the session, through <see cref="StoredMethodBinder"/>, in the very save that
/// settles the invoice. Saving the method never decides the payment: no consent, a revoked one, a method the consent
/// cannot take, or a reference the host cannot keep leave the invoice paid and bind nothing. A session the gateway declined will never
/// store a method, so the consent recorded for it is revoked (<see cref="UnboundConsentRevoker"/>); an invoice settled another
/// way has its session's consent revoked by <c>EndSessionConsentOnPaymentReceivedHandler</c> when it turns paid.
/// </remarks>
public sealed class CompleteGatewayPaymentHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the configured payment plugin for a module id.</summary>
    private readonly IPaymentPluginResolver _pluginResolver;

    /// <summary>Wolverine message bus, used to trigger the linked order's fulfillment.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<CompleteGatewayPaymentHandler> _logger;

    /// <summary>The clock every moment in this handler is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Puts what the gateway took beyond the amount due on the client's credit balance.</summary>
    private readonly IClientCredit _clientCredit;

    /// <summary>Binds the method the gateway stored to the consent given for the payment.</summary>
    private readonly StoredMethodBinder _binder;

    /// <summary>Ends the consent recorded for a session that will never store a method.</summary>
    private readonly UnboundConsentRevoker _consents;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="pluginResolver">Resolves the configured payment plugin for a module id.</param>
    /// <param name="bus">Wolverine message bus.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="clock">The clock the current moment is read from.</param>
    /// <param name="clientCredit">Puts what the gateway took beyond the amount due on the client's credit balance.</param>
    /// <param name="binder">Binds the method the gateway stored to the consent given for the payment.</param>
    /// <param name="consents">Ends the consent recorded for a session that will never store a method.</param>
    public CompleteGatewayPaymentHandler(
        IHostpanelDbContext context,
        IPaymentPluginResolver pluginResolver,
        IMessageBus bus,
        ILogger<CompleteGatewayPaymentHandler> logger,
        IClock clock,
        IClientCredit clientCredit,
        StoredMethodBinder binder,
        UnboundConsentRevoker consents)
    {
        _context = context;
        _pluginResolver = pluginResolver;
        _bus = bus;
        _logger = logger;
        _clock = clock;
        _clientCredit = clientCredit;
        _binder = binder;
        _consents = consents;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The complete command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The completion state, or <c>INVOICE_NOT_FOUND</c>, <c>GATEWAY_SESSION_NOT_FOUND</c>,
    /// <c>PAYMENT_PLUGIN_NOT_CONFIGURED</c>, <c>PAYMENT_GATEWAY_SERVICE_UNAVAILABLE</c> when the plugin throws while completing a return
    /// (the status is then not read), or <c>GATEWAY_PAYMENT_MISMATCH</c> when the gateway
    /// reports a paid amount below what the invoice owes, or another currency (the invoice stays
    /// unpaid). A paid amount above what is owed (a payment recorded while the session was open)
    /// settles the invoice and puts the rest on the client's credit balance, and staff are alerted
    /// after the save that credited it; a replay finds the ledger row and does not alert again. A paid
    /// status without an amount is a mismatch. A session charged in another currency that took its whole quoted charge while
    /// the invoice came to owe more after the quote was locked answers <c>GATEWAY_PAYMENT_DUE_CHANGED</c>: the money is put on
    /// the client's balance (or held for an operator) and staff are told once, as for a payment the invoice could not record.
    /// A paid status with no payment reference at all (neither
    /// the gateway's transaction id nor the invoice's session id) is a mismatch too: nothing is
    /// recorded or credited, and staff are alerted once per session through
    /// <see cref="GatewayPaymentWithoutReferenceEvent"/>. When another path settled or closed the
    /// invoice while the session was open, whatever the session took that the ledger does not hold
    /// goes to the client's balance (<c>INVOICE_NOT_PAYABLE</c> when the invoice was closed unpaid). An invoice waiting for a
    /// manual bank transfer is settled by a payment the session took in full: the wait ends and the transfer is not needed.
    /// The method the gateway stored for the payment, when it reports one, is bound to the consent of the session in the
    /// same save; it never fails the payment. A declined session has the consent recorded for it revoked.
    /// </returns>
    public async Task<Result<GatewayCompletionDto>> HandleAsync(
        CompleteGatewayPaymentCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        // Payments are loaded because the gateway's amount is compared with what is still due.
        var invoice = await _context.Invoices
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == cmd.InvoiceId, ct);
        if (invoice is null)
        {
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.INVOICE_NOT_FOUND);
        }

        if (invoice.IsSettled)
        {
            return await CompleteSettledAsync(invoice, ct);
        }

        if (invoice.GatewayModule is null || invoice.GatewayOrderId is null)
        {
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.GATEWAY_SESSION_NOT_FOUND);
        }

        var plugin = await _pluginResolver.ResolveAsync(invoice.GatewayModule, ct);
        if (plugin is null)
        {
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.PAYMENT_PLUGIN_NOT_CONFIGURED);
        }

        // A payment that is finished by what the payer's browser brings back is completed first; the status is read after it,
        // from the gateway, and is what decides, never the value the completion step answered.
        if (cmd.ReturnParameters is { } returned && !await TryCompleteFromReturnAsync(plugin, invoice, returned, ct))
        {
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.PAYMENT_GATEWAY_SERVICE_UNAVAILABLE);
        }

        // The session this completion reads; kept apart from the invoice, whose session a conflicting writer may replace.
        var paidOrderId = invoice.GatewayOrderId;
        var status = await plugin.GetStatusAsync(paidOrderId, ct);

        if (status.State != GatewayPaymentState.Paid)
        {
            _logger.LogInformation(
                "Invoice {InvoiceId} gateway session {GatewayOrderId} is {State} ({Raw}).",
                invoice.Id, invoice.GatewayOrderId, status.State, status.RawStatus);

            // Why the gateway did not take the attempt, in the host's own terms: stored with the session so the client can be
            // told, and answered here for the result page. The gateway's own text (RawStatus) stays in the log above.
            var failure = status.FailureReason.ToHostReason();
            invoice.RecordGatewayFailure(failure);

            // A declined session is final (a new attempt is allowed past it), so the method it was asked to keep is never stored.
            // That save stores the reason too; a pending session with a reason saves it on its own.
            if (status.State != GatewayPaymentState.Pending)
            {
                await RevokeDeclinedSessionConsentAsync(invoice, invoice.GatewayModule, invoice.GatewayOrderId, ct);
            }
            else if (failure is not null)
            {
                await SaveFailureReasonAsync(invoice, ct);
            }

            return Result<GatewayCompletionDto>.Success(new GatewayCompletionDto(
                status.State == GatewayPaymentState.Pending
                    ? GatewayCompletionState.Pending
                    : GatewayCompletionState.Declined,
                invoice.GatewayFailureReason));
        }

        var dueMinor = CurrencyCode.ToMinorUnits(invoice.AmountDue, invoice.Currency);

        // A paid status with no amount says nothing about what was taken, so it is not a settlement. A session charged in
        // another currency is weighed in the invoice currency at the rate locked when it was opened.
        var convertedMinor = await PaidInInvoiceCurrencyAsync(invoice, invoice.GatewayModule, invoice.GatewayOrderId, status, ct);
        if (convertedMinor is { } shortMinor
            && shortMinor < dueMinor
            && await DueRoseAfterQuoteAsync(invoice.GatewayModule, invoice.GatewayOrderId, shortMinor, ct)
            && PickReference(status, invoice.GatewayOrderId) is { } heldReference)
        {
            // The gateway took the whole charge it was quoted, but the invoice came to owe more after the quote was locked
            // (a line or the tax went up): the charge cannot settle it. It is not refused silently: the money is put on the
            // client's balance (or held for an operator when it cannot be), staff are told once through the ledger row that
            // also keeps a replay from doing it again, and the client is answered with what happened.
            _logger.LogWarning(
                "Invoice {InvoiceId} gateway session {GatewayOrderId} took its whole quoted charge, but the invoice now owes {Due} minor units more than was quoted; the payment is kept off the invoice and staff are told.",
                invoice.Id, invoice.GatewayOrderId, dueMinor - shortMinor);
            await HandBackUnrecordedAsync(invoice, invoice.GatewayModule, invoice.GatewayOrderId, heldReference, status, ct);
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.GATEWAY_PAYMENT_DUE_CHANGED);
        }

        if (convertedMinor is not { } paidMinor || paidMinor < dueMinor)
        {
            _logger.LogWarning(
                "Invoice {InvoiceId} gateway session {GatewayOrderId} reports {Amount} in {Currency}, which is not what the invoice owes; not marked paid.",
                invoice.Id, invoice.GatewayOrderId, status.AmountMinor, status.Currency);
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.GATEWAY_PAYMENT_MISMATCH);
        }

        // Without any reference the payment cannot be told apart from another on the ledger, so a
        // replay could not recognise it: nothing is settled or credited, and an operator is told.
        var gatewayTransactionId = PickReference(status, invoice.GatewayOrderId);
        if (gatewayTransactionId is null)
        {
            _logger.LogCritical(
                "Invoice {InvoiceId} gateway session through {Module} reports paid but neither the gateway nor the invoice carries a payment reference; held for an operator, nothing recorded or credited.",
                invoice.Id, invoice.GatewayModule);
            await AlertWithoutReferenceAsync(invoice, invoice.GatewayModule, status, ct);
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.GATEWAY_PAYMENT_MISMATCH);
        }

        // The ledger row is saved with the Paid mark; the concurrent-completion guard below then
        // makes "ledger row exists" and "invoice is Paid" one atomic fact.
        var module = invoice.GatewayModule;

        // The payer chose a bank transfer after this session was opened and then finished the card payment anyway: the
        // gateway has the money, so the invoice is settled with it and the transfer wait ends. A transfer that arrives later
        // finds nothing waiting and is staff's to return.
        if (invoice.IsBankTransferPending)
        {
            invoice.WithdrawBankTransfer(_clock.UtcNow);
        }

        var ledgerRow = invoice.Settle(
            module, gatewayTransactionId, _clock.UtcNow, TransactionSource.GatewayPayment, throughGatewaySession: true);
        if (ledgerRow is not null)
        {
            _context.Transactions.Add(ledgerRow);
        }

        // A credit top-up reaches the balance in this save, the one that marks it paid, so the replay and the racing paths
        // that find it settled add nothing.
        var toppedUp = await _clientCredit.CreditPaidTopUpAsync(invoice, ledgerRow, ct);
        if (toppedUp.IsFailure)
        {
            return Result<GatewayCompletionDto>.FailureCode(toppedUp.ErrorCode!);
        }

        // The session was opened for the amount due then; a payment recorded while it was open
        // lowered what is due now, so the gateway took more than the settlement records. The rest
        // belongs to the client and is kept on their balance, in the same save. The credit line carries the payment's
        // reference, so a later reversal of this payment finds the part that went to the balance and takes it back too.
        var surplus = CurrencyCode.FromMinorUnits(Math.Max(paidMinor - dueMinor, 0L), invoice.Currency);
        if (paidMinor > dueMinor)
        {
            var credited = await _clientCredit.AddAsync(
                new ClientCreditChange(
                    invoice.ClientId, surplus, CreditMovementType.PaymentSurplus, invoice.Id, Reference: gatewayTransactionId),
                ct);
            if (credited.IsFailure)
            {
                return Result<GatewayCompletionDto>.FailureCode(credited.ErrorCode!);
            }
        }

        await BindSavedMethodAsync(invoice, module, status, ct);

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            // Another writer changed the invoice between our read and our write: the result-page
            // auto-check racing the reconciler or a retried click completing this same payment, an
            // admin recording another payment, or an admin cancelling it. The failed changes are
            // dropped so the invoice and the ledger are read as the database holds them. The method binding was part of
            // the dropped changes: a concurrent completion of this same payment bound it in its own save, and a path that
            // settled the invoice another way leaves the consent unbound, as a payment with no stored method does.
            _context.DetachAll();
            var outcome = await CompleteAfterConflictAsync(cmd.InvoiceId, module, paidOrderId, gatewayTransactionId, status, ct);
            if (outcome is null)
            {
                throw;
            }

            return outcome;
        }

        // Published only after the save, like the reconciler's stalled alert: a save that lost to a
        // conflict above publishes nothing, and a replay finds the ledger row and publishes nothing.
        // A crash between the save and the publish loses the alert; it is never sent a second time.
        if (paidMinor > dueMinor)
        {
            await _bus.PublishAsync(new GatewayPaymentCreditedEvent(
                invoice.Id, invoice.ClientId, module, gatewayTransactionId, surplus, invoice.Currency, Credited: true)
            {
                OccurredAt = _clock.UtcNow,
            });
        }

        await _bus.InvokeAsync(new FulfillInvoicedOrderCommand(invoice.Id), ct);

        return Result<GatewayCompletionDto>.Success(new GatewayCompletionDto(GatewayCompletionState.Paid));
    }

    /// <summary>
    /// Hands the request the payer came back with to the plugin that completes a payment from it
    /// (<see cref="IPaymentReturnPlugin"/>), within <see cref="PaymentReturnLimits"/>. A plugin without that capability has
    /// nothing to complete and is left alone: its status is all the host reads. The plugin may be asked again for the same
    /// payment (the payer returns twice), which its contract makes idempotent.
    /// </summary>
    /// <param name="plugin">The payment plugin of the invoice's session.</param>
    /// <param name="invoice">The invoice being completed.</param>
    /// <param name="returned">The names and values of the return request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="false"/> when the plugin threw: whether it charged is unknown, so the status is not read now and the
    /// reconciliation job settles the payment if it was taken; <see langword="true"/> otherwise.
    /// </returns>
    private async Task<bool> TryCompleteFromReturnAsync(
        IPaymentPlugin plugin, Invoice invoice, IReadOnlyList<PaymentReturnParameterDto> returned, CancellationToken ct)
    {
        if (plugin is not IPaymentReturnPlugin returnPlugin)
        {
            return true;
        }

        try
        {
            await returnPlugin.CompleteAsync(invoice.GatewayOrderId!, returned.ToPluginParameters(), ct);
            return true;
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            // The plugin's exceptions are its own types; the gateway's text stays in the log, the response carries the code.
            _logger.LogWarning(
                ex,
                "Payment plugin {Module} could not complete the payment of invoice {InvoiceId} from the return request.",
                invoice.GatewayModule, invoice.Id);
            return false;
        }
    }

    /// <summary>
    /// Binds the method the gateway stored for a paid session to the client's consent for that session, staging the
    /// change for the save that settles the invoice. It never fails the payment: a status without a method (the payer did
    /// not ask to save, or the plugin does not support it), a session with no active consent, a method the consent cannot
    /// take, and a reference the host cannot keep are logged and leave the consent without a method.
    /// </summary>
    /// <param name="invoice">The invoice being settled (tracked).</param>
    /// <param name="module">The plugin id of the session that took the money.</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the binding is staged; the caller saves.</returns>
    private async Task BindSavedMethodAsync(Invoice invoice, string module, GatewayPaymentStatus status, CancellationToken ct)
    {
        if (status.SavedMethod is not { } saved)
        {
            return;
        }

        if (!StoredMethodBinder.CanKeep(saved.MethodRef))
        {
            _logger.LogWarning(
                "Invoice {InvoiceId} gateway session through {Module} stored a method with a reference the host cannot keep; nothing is bound.",
                invoice.Id, module);
            return;
        }

        // Found by the invoice's own client as well as the session, so a session of someone else's binds nothing.
        var consent = await _context.CardChargeConsents.FirstOrDefaultAsync(
            c => c.ClientId == invoice.ClientId && c.GatewayModuleId == module && c.SessionId == invoice.GatewayOrderId && c.RevokedAt == null,
            ct);
        if (consent is null)
        {
            _logger.LogInformation(
                "Invoice {InvoiceId} gateway session through {Module} stored a method but holds no active consent for it; nothing is bound.",
                invoice.Id, module);
            return;
        }

        if (!await _binder.TryBindAsync(consent, saved.MethodRef, ct))
        {
            _logger.LogWarning(
                "Invoice {InvoiceId} gateway session through {Module} stored a method, but its consent {ConsentId} already covers a different one; nothing is bound.",
                invoice.Id, module, consent.Id);
        }
    }

    /// <summary>
    /// Saves the failure reason recorded for a session that is still pending. A save that loses to another writer is logged
    /// and dropped: the reason is informational, and the next completion or reconciler pass records it again.
    /// </summary>
    /// <param name="invoice">The invoice the session belongs to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the reason is saved, or the save was dropped.</returns>
    private async Task SaveFailureReasonAsync(Invoice invoice, CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            _logger.LogInformation(
                "Invoice {InvoiceId} changed while the failure reason of its pending gateway session was saved; the next completion records it again.",
                invoice.Id);
        }
    }

    /// <summary>
    /// Revokes the consent recorded for a session the gateway declined and saves it. A consent that already covers a method
    /// is left alone. A save that loses to another writer (the client revoked the consent, or a completion bound it) drops
    /// only the consents this call revoked, never what else the context tracks, and is logged: the session stays declined, so
    /// the next completion of it revokes again.
    /// </summary>
    /// <param name="invoice">The invoice the declined session was opened for.</param>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="gatewayOrderId">The gateway-side order of the session, which keys its consent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the consent is revoked and saved, or the save was dropped.</returns>
    private async Task RevokeDeclinedSessionConsentAsync(Invoice invoice, string module, string gatewayOrderId, CancellationToken ct)
    {
        var revoked = await _consents.RevokeAsync(invoice.ClientId, module, gatewayOrderId, ct);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            foreach (var consent in revoked)
            {
                _context.Detach(consent);
            }

            _logger.LogInformation(
                "Invoice {InvoiceId} declined gateway session {GatewayOrderId} changed its consent while it was being revoked; the next completion revokes it again.",
                invoice.Id, gatewayOrderId);
        }
    }

    /// <summary>
    /// Answers for an invoice that is already settled. When it still holds a session no payment was
    /// recorded through (another path settled it while the session was open), the gateway is asked
    /// whether that session took money too, and money it took that the ledger does not hold is put
    /// on the client's balance. The linked order is fulfilled either way: fulfilment is idempotent,
    /// and a completion whose save landed but whose fulfilment failed is finished by this replay.
    /// </summary>
    /// <param name="invoice">The settled invoice (tracked, payments loaded).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Paid completion state.</returns>
    private async Task<Result<GatewayCompletionDto>> CompleteSettledAsync(Invoice invoice, CancellationToken ct)
    {
        if (invoice is { GatewayModule: { } module, GatewayOrderId: { } orderId }
            && !invoice.WasPaidThrough(module))
        {
            var plugin = await _pluginResolver.ResolveAsync(module, ct);
            if (plugin is not null)
            {
                var status = await plugin.GetStatusAsync(orderId, ct);
                if (status.State == GatewayPaymentState.Paid)
                {
                    var reference = PickReference(status, orderId);
                    if (reference is null)
                    {
                        // No reference means a replay could not recognise the payment, so it is never credited.
                        _logger.LogCritical(
                            "Invoice {InvoiceId} gateway session through {Module} reports paid but carries no payment reference while the invoice could not record it; held for an operator, nothing recorded or credited.",
                            invoice.Id, module);
                        await AlertWithoutReferenceAsync(invoice, module, status, ct);
                    }
                    else
                    {
                        await HandBackUnrecordedAsync(invoice, module, orderId, reference, status, ct);
                    }
                }
            }
        }

        await _bus.InvokeAsync(new FulfillInvoicedOrderCommand(invoice.Id), ct);
        return Result<GatewayCompletionDto>.Success(new GatewayCompletionDto(GatewayCompletionState.Paid));
    }

    /// <summary>
    /// Decides a paid completion whose save lost to another writer, from the invoice and ledger as
    /// the database now holds them.
    /// </summary>
    /// <param name="invoiceId">The invoice id.</param>
    /// <param name="module">The plugin id of the session that took the money.</param>
    /// <param name="gatewayOrderId">The gateway's id of the session that took the money.</param>
    /// <param name="reference">The gateway's reference of the payment.</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Paid when this payment is on the ledger (a concurrent completion) or another path settled the
    /// invoice (the money then goes to the balance); <c>INVOICE_NOT_PAYABLE</c> when the invoice was
    /// closed without payment, the money going to the balance; <see langword="null"/> when the
    /// invoice is still open, so the conflict is the caller's to raise.
    /// </returns>
    private async Task<Result<GatewayCompletionDto>?> CompleteAfterConflictAsync(
        int invoiceId, string module, string gatewayOrderId, string reference, GatewayPaymentStatus status, CancellationToken ct)
    {
        var current = await _context.Invoices
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (current is null || current.IsPayable || current.IsBankTransferPending)
        {
            return null;
        }

        if (current.Transactions.Any(t => t.TransactionId == reference) || await _context.IsRecordedAsync(module, reference, ct))
        {
            _logger.LogInformation("Invoice {InvoiceId} was already marked paid by a concurrent completion.", invoiceId);
        }
        else
        {
            await HandBackUnrecordedAsync(current, module, gatewayOrderId, reference, status, ct);
        }

        if (!current.IsSettled)
        {
            return Result<GatewayCompletionDto>.FailureCode(HostpanelErrorCodes.INVOICE_NOT_PAYABLE);
        }

        await _bus.InvokeAsync(new FulfillInvoicedOrderCommand(current.Id), ct);
        return Result<GatewayCompletionDto>.Success(new GatewayCompletionDto(GatewayCompletionState.Paid));
    }

    /// <summary>
    /// Puts the whole amount a gateway session took on the client's credit balance when the invoice
    /// could not record it (another path settled it, it was closed, or it came to owe more than the session's locked quote
    /// covered), the same rule as the part
    /// above what is due on a settlement. The money is written to the ledger under the gateway's
    /// reference in the same save, so a replay finds it there and never credits it twice, and staff are
    /// told after that save, once, through <see cref="GatewayPaymentCreditedEvent"/>. Money in
    /// another currency than the client's billing currency, or that the gateway reports without an
    /// amount, is not credited: it is written as held and raised as a critical log line for an operator.
    /// </summary>
    /// <param name="invoice">The invoice the session was opened for (tracked).</param>
    /// <param name="module">The plugin id of the session that took the money.</param>
    /// <param name="gatewayOrderId">
    /// The gateway's id of the session that took the money, whose quote converts its amount; not the invoice's current
    /// session, which another path may have replaced or cleared since.
    /// </param>
    /// <param name="reference">The gateway's reference of the payment (never empty).</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the outcome is saved.</returns>
    private async Task HandBackUnrecordedAsync(
        Invoice invoice, string module, string gatewayOrderId, string reference, GatewayPaymentStatus status, CancellationToken ct)
    {
        // Recorded on the invoice's own payment history or on the ledger: the money is accounted for.
        if (invoice.Transactions.Any(t => t.TransactionId == reference) || await _context.IsRecordedAsync(module, reference, ct))
        {
            return;
        }

        if (status.AmountMinor is not { } reportedMinor || reportedMinor <= 0)
        {
            _logger.LogCritical(
                "Invoice {InvoiceId} gateway session {Reference} through {Module} reports paid with no amount while the invoice could not record it; an operator has to settle it.",
                invoice.Id, reference, module);
            return;
        }

        // Money taken in another currency is worth its locked-rate equivalent; money in a currency nothing explains is held
        // at its reported figure for an operator, never credited.
        var paidMinor = await PaidInInvoiceCurrencyAsync(invoice, module, gatewayOrderId, status, ct);
        var amount = CurrencyCode.FromMinorUnits(paidMinor ?? reportedMinor, invoice.Currency);
        var creditable = paidMinor is not null
            && await _bus.IsClientBillingCurrencyAsync(invoice, invoice.Currency, ct);

        // Not linked to the invoice: none of this money pays it. The entry that holds the gateway money also carries the
        // credit movement, so the credit history needs no second line for it.
        var entry = NewHandBackEntry(invoice, module, reference, amount, credited: creditable);
        var credit = creditable
            && (await _clientCredit.AddAsync(
                new ClientCreditChange(invoice.ClientId, amount, CreditMovementType.PaymentSurplus, invoice.Id, Entry: entry), ct)).IsSuccess;
        if (!credit)
        {
            _logger.LogCritical(
                "Invoice {InvoiceId} gateway payment {Reference} of {Amount} through {Module} could not be recorded or credited; held for an operator.",
                invoice.Id, reference, amount, module);

            // The credit did not happen (the client is gone), so the entry is rebuilt as held, without a credit movement.
            entry = NewHandBackEntry(invoice, module, reference, amount, credited: false);
        }

        _context.Transactions.Add(entry);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            // The ledger refuses a second gateway payment under one reference, and answers that the same
            // way as any lost save. Only when the payment is on the ledger now was it a concurrent request
            // that recorded it: the money is accounted for, so this replay stands down without recording
            // or alerting a second time. Any other lost save (the client's balance moved) is the caller's.
            _context.DetachAll();
            if (!await _context.IsRecordedAsync(module, reference, ct))
            {
                throw;
            }

            _logger.LogInformation(
                "Gateway payment {Reference} through {Module} was recorded by a concurrent request; nothing is recorded again.",
                reference, module);
            return;
        }

        // After the save, so a failed save repeats the whole hand-back instead of alerting about money
        // that was not recorded; once saved, the next pass finds the ledger row and returns above, so
        // staff are not told again (a crash right here loses the alert, it never repeats it).
        await _bus.PublishAsync(new GatewayPaymentCreditedEvent(
            invoice.Id, invoice.ClientId, module, reference, amount, invoice.Currency, credit)
        {
            OccurredAt = _clock.UtcNow,
        });
    }

    /// <summary>
    /// Builds the ledger entry for gateway money the invoice could not take: the whole amount, under the gateway's
    /// reference, not linked to the invoice.
    /// </summary>
    /// <param name="invoice">The invoice the session was opened for.</param>
    /// <param name="module">The plugin id of the session that took the money.</param>
    /// <param name="reference">The gateway's reference of the payment.</param>
    /// <param name="amount">The amount the gateway took, in the invoice currency.</param>
    /// <param name="credited">Whether the money goes to the client's balance, otherwise it is held for an operator.</param>
    /// <returns>The entry, not yet added to the context.</returns>
    private Transaction NewHandBackEntry(Invoice invoice, string module, string reference, decimal amount, bool credited) =>
        Transaction.Create(
            invoice.ClientId,
            _clock.UtcNow,
            credited
                ? $"Gateway payment for Invoice #{invoice.Id} credited to balance"
                : $"Gateway payment for Invoice #{invoice.Id} held for operator review",
            reference,
            null,
            module,
            amount,
            0m,
            0m,
            addedToCredit: credited,
            invoice.Currency,
            TransactionSource.GatewayPayment);

    /// <summary>
    /// Tells staff, once per session, that the gateway reported a payment as paid with no reference to
    /// record it under. The mark is saved first and the alert published after, like the reconciler's
    /// stalled alert: a failed save repeats the whole step on the next pass instead of alerting about an
    /// unsaved mark, and once saved a replay finds the mark and sends nothing. A crash between the save
    /// and the publish loses the alert; it is never sent a second time. Nothing but the mark is written.
    /// </summary>
    /// <param name="invoice">The invoice the session was opened for (tracked), open or already settled.</param>
    /// <param name="module">The plugin id of the session that reported the payment.</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the mark is saved and the alert published, or skipped.</returns>
    private async Task AlertWithoutReferenceAsync(
        Invoice invoice, string module, GatewayPaymentStatus status, CancellationToken ct)
    {
        if (invoice.GatewayUnreferencedNotifiedAt is not null)
        {
            return;
        }

        var now = _clock.UtcNow;
        invoice.MarkGatewayUnreferencedNotified(now);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            // Another writer changed the invoice first. The mark was not saved, so the next pass for
            // this session tells staff; the refusal this call belongs to is unaffected.
            _context.DetachAll();
            _logger.LogWarning(
                "Invoice {InvoiceId} changed while staff were being told about a payment without a reference; they are told on the next pass.",
                invoice.Id);
            return;
        }

        // The gateway's figure is in the gateway's own currency, so it is printed only when that currency
        // is reported and is the invoice's; otherwise a wrong amount would reach staff, and none is given.
        decimal? amount = null;
        if (status.Currency is not null
            && await PaidInInvoiceCurrencyAsync(invoice, module, invoice.GatewayOrderId, status, ct) is { } minor)
        {
            amount = CurrencyCode.FromMinorUnits(minor, invoice.Currency);
        }

        await _bus.PublishAsync(new GatewayPaymentWithoutReferenceEvent(
            invoice.Id, invoice.ClientId, module, amount, invoice.Currency)
        {
            OccurredAt = now,
        });
    }

    /// <summary>
    /// Picks the reference a payment is recorded and recognised by: the gateway's transaction id when
    /// it has one, else the session id the invoice holds. An empty or blank value is no reference,
    /// because <c>??</c> would keep it and every replay would then look for a row it cannot match.
    /// The reference is trimmed, so the value stored is the value a replay looks up.
    /// </summary>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="orderId">The gateway session id stored on the invoice.</param>
    /// <returns>The trimmed reference, or <see langword="null"/> when neither source holds a usable one.</returns>
    private static string? PickReference(GatewayPaymentStatus status, string? orderId)
    {
        if (!string.IsNullOrWhiteSpace(status.TransactionId))
        {
            return status.TransactionId.Trim();
        }

        return string.IsNullOrWhiteSpace(orderId) ? null : orderId.Trim();
    }

    /// <summary>
    /// Whether the gateway took the money in the invoice's currency. A currency the gateway does
    /// not report cannot be compared and is not held against it.
    /// </summary>
    /// <param name="invoice">The invoice being completed.</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the reported currency does not contradict the invoice.</returns>
    private async Task<bool> MatchesCurrencyAsync(Invoice invoice, GatewayPaymentStatus status, CancellationToken ct)
    {
        if (status.Currency is null)
        {
            return true;
        }

        var numeric = await _context.Currencies
            .AsNoTracking()
            .Where(c => c.Code == invoice.Currency)
            .Select(c => c.Numeric)
            .FirstOrDefaultAsync(ct);
        return numeric is not null
            && int.TryParse(numeric, out var expected)
            && int.TryParse(status.Currency, out var reported)
            && expected == reported;
    }

    /// <summary>
    /// What the gateway took, in the invoice currency's minor units. A session opened in the invoice currency is taken at
    /// its word when the reported currency is the invoice's. A session charged in another currency is weighed against the
    /// quote locked when it was opened (<see cref="GatewayChargeQuote"/>): the reported currency must be the quoted one and
    /// the amount is converted at the locked rate, never at today's.
    /// </summary>
    /// <param name="invoice">The invoice the session was opened for.</param>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="orderId">The gateway session id, or <see langword="null"/> when the invoice holds none.</param>
    /// <param name="status">The gateway's paid status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The amount in the invoice currency's minor units, or <see langword="null"/> when no amount is reported or its currency is not the one expected.</returns>
    private async Task<long?> PaidInInvoiceCurrencyAsync(
        Invoice invoice, string module, string? orderId, GatewayPaymentStatus status, CancellationToken ct)
    {
        if (status.AmountMinor is not { } reportedMinor)
        {
            return null;
        }

        var quote = await FindQuoteAsync(module, orderId, ct);
        if (quote is null)
        {
            return await MatchesCurrencyAsync(invoice, status, ct) ? reportedMinor : null;
        }

        // A plugin that reports no currency charges in the one it was asked to; one that reports another is a mismatch.
        var sameInvoice = quote.InvoiceId == invoice.Id
            && string.Equals(quote.InvoiceCurrency, invoice.Currency, StringComparison.OrdinalIgnoreCase);
        return sameInvoice && (status.Currency is null || quote.IsChargeCurrency(status.Currency))
            ? quote.ToInvoiceMinor(reportedMinor)
            : null;
    }

    /// <summary>
    /// Whether a session charged in another currency took at least the whole invoice amount its quote converted, so a charge
    /// short of what the invoice owes now means the invoice came to owe more after the quote was locked, not that the gateway
    /// took too little.
    /// </summary>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="orderId">The gateway session id.</param>
    /// <param name="paidMinor">What the gateway took, converted into the invoice currency's minor units.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the session has a quote and the charge covered its invoice amount.</returns>
    private async Task<bool> DueRoseAfterQuoteAsync(string module, string orderId, long paidMinor, CancellationToken ct) =>
        await FindQuoteAsync(module, orderId, ct) is { } quote && paidMinor >= quote.InvoiceAmountMinor;

    /// <summary>The quote locked when a session was opened in another currency than the invoice's, if any.</summary>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="orderId">The gateway session id, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The quote, untracked, or <see langword="null"/>.</returns>
    private async Task<GatewayChargeQuote?> FindQuoteAsync(string module, string? orderId, CancellationToken ct) =>
        orderId is null
            ? null
            : await _context.GatewayChargeQuotes
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.GatewayModuleId == module && q.GatewayOrderId == orderId, ct);
}
