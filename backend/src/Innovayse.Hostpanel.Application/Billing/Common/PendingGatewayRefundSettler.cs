using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Billing.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Asks a payment plugin with <see cref="IPaymentRefundStatePlugin"/> where a <see cref="PendingGatewayRefund"/> stands
/// and applies the answer: a completed refund is recorded on the invoice and the ledger in the same save that closes the
/// record, a failed one releases its reservation, and a pending one only notes the check. A completed refund the invoice
/// refuses for good (it is no longer refundable, or the amount no longer fits) is moved to
/// <see cref="PendingGatewayRefundStatus.NeedsAttention"/> for staff; only a refund that waits for another refund of the
/// invoice to finish is retried. Every check is stamped, whatever its outcome, so the scheduled pass always moves on to the
/// refunds it looked at least recently. A credit note issued for the refund is applied or voided in the same save. Used by the scheduled pass and by a plugin's request to read an order, so both settle
/// the same way.
/// </summary>
/// <remarks>
/// Idempotent: a record that is no longer pending is never touched again, a completed refund whose reference is already
/// on the invoice is not recorded twice, and two settlers racing on one record lose on its concurrency token, the loser's
/// staged changes detached so nothing is recorded twice. Nothing here moves money: the plugin is only asked to read.
/// </remarks>
public sealed class PendingGatewayRefundSettler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the payment plugin that started the refund.</summary>
    private readonly IPaymentPluginResolver _pluginResolver;

    /// <summary>Records the activity log line of a credit note voided because its refund was never paid out.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock the moment of a check is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<PendingGatewayRefundSettler> _logger;

    /// <summary>Initializes the settler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="pluginResolver">Resolves the payment plugin that started the refund.</param>
    /// <param name="activity">Records the activity log line of a voided credit note.</param>
    /// <param name="clock">The clock the moment of a check is read from.</param>
    /// <param name="logger">Structured logger.</param>
    public PendingGatewayRefundSettler(
        IHostpanelDbContext context,
        IPaymentPluginResolver pluginResolver,
        IActivityLogger activity,
        IClock clock,
        ILogger<PendingGatewayRefundSettler> logger)
    {
        _context = context;
        _pluginResolver = pluginResolver;
        _activity = activity;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Settles every pending refund of one gateway order, as a plugin's read request asks.</summary>
    /// <param name="module">The plugin id that asked; only its own refunds are read.</param>
    /// <param name="gatewayOrderId">The gateway-side order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once each refund was asked about.</returns>
    public async Task SettleOrderAsync(string module, string gatewayOrderId, CancellationToken ct)
    {
        var ids = await _context.PendingGatewayRefunds
            .AsNoTracking()
            .Where(r => r.GatewayModuleId == module && r.GatewayOrderId == gatewayOrderId
                && r.Status == PendingGatewayRefundStatus.Pending)
            .OrderBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(ct);

        foreach (var id in ids)
        {
            await SettleAsync(id, ct);
        }
    }

    /// <summary>
    /// Asks the plugin about one pending refund and applies the answer. A plugin that is gone, has lost the capability or
    /// cannot answer leaves the record pending for the next check, with the check stamped.
    /// </summary>
    /// <param name="pendingRefundId">The id of the <see cref="PendingGatewayRefund"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the record stands afterwards; <see langword="null"/> when it does not exist.</returns>
    public async Task<PendingGatewayRefundStatus?> SettleAsync(int pendingRefundId, CancellationToken ct)
    {
        var record = await _context.PendingGatewayRefunds.FirstOrDefaultAsync(r => r.Id == pendingRefundId, ct);
        if (record is null)
        {
            return null;
        }

        if (!record.IsPending)
        {
            return record.Status;
        }

        if (await _pluginResolver.ResolveAsync(record.GatewayModuleId, ct) is not IPaymentRefundStatePlugin plugin)
        {
            _logger.LogWarning(
                "Pending refund {PendingRefundId} of invoice {InvoiceId} cannot be checked: plugin {Module} is not available with refund states.",
                record.Id, record.InvoiceId, record.GatewayModuleId);
            return await MarkCheckedAsync(record);
        }

        // The record's minor amounts are in the currency the session charged, as they were when the refund started.
        var invoiceCurrency = await _context.Invoices
            .AsNoTracking()
            .Where(i => i.Id == record.InvoiceId)
            .Select(i => i.Currency)
            .FirstAsync(ct);
        var chargeCurrency = await _context.ChargeCurrencyNumericAsync(
            record.GatewayModuleId, record.GatewayOrderId, invoiceCurrency, ct);
        var instruction = new RefundInstruction(
            record.GatewayOrderId, record.AmountMinor, record.RefundId, record.AlreadyRefundedMinor)
        {
            TransactionId = record.PaymentTransactionId,
            Currency = chargeCurrency,
        };

        PaymentRefundResult result;
        try
        {
            result = await plugin.GetRefundStateAsync(instruction, record.GatewayReference, ct);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            _logger.LogWarning(
                ex, "Reading pending refund {PendingRefundId} of invoice {InvoiceId} through {Module} failed; it is checked again later.",
                record.Id, record.InvoiceId, record.GatewayModuleId);
            return await MarkCheckedAsync(record);
        }

        return await ApplyAsync(record, result, ct);
    }

    /// <summary>
    /// Applies a plugin's answer to a tracked pending record and saves it; a save that loses to a concurrent write is
    /// detached and left for the next check.
    /// </summary>
    /// <param name="record">The tracked pending record.</param>
    /// <param name="result">The plugin's answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the record stands afterwards.</returns>
    private async Task<PendingGatewayRefundStatus> ApplyAsync(
        PendingGatewayRefund record, PaymentRefundResult result, CancellationToken ct)
    {
        var now = _clock.UtcNow;

        // The reference identifies the refund; an answer about another one is not applied.
        if (!string.Equals(result.GatewayReference, record.GatewayReference, StringComparison.Ordinal))
        {
            _logger.LogError(
                "Plugin {Module} answered pending refund {PendingRefundId} with another reference; ignored.",
                record.GatewayModuleId, record.Id);
            return await MarkCheckedAsync(record);
        }

        switch (result.State)
        {
            case PaymentRefundState.Completed:
                await RecordCompletedAsync(record, now, ct);
                break;

            case PaymentRefundState.Failed:
                record.Fail(now);
                _logger.LogInformation(
                    "Pending refund {PendingRefundId} of invoice {InvoiceId} ended without a payout; its amount is released.",
                    record.Id, record.InvoiceId);
                break;

            default:
                record.StillPending(AcceptableClaimUrl(result), now);
                break;
        }

        if (!record.IsPending)
        {
            await SettleCreditNoteAsync(record, now, ct);
        }

        return await SaveAsync(record);
    }

    /// <summary>Stages the outcome of a settled refund on the credit note issued for it, saved with the refund's own outcome.</summary>
    /// <param name="record">The settled record.</param>
    /// <param name="now">The current moment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the note's outcome is staged, or there is no note.</returns>
    private async Task SettleCreditNoteAsync(PendingGatewayRefund record, DateTimeOffset now, CancellationToken ct)
    {
        if (record.CreditNoteNumber is not { } number)
        {
            return;
        }

        var note = await _context.CreditNotes.FirstAsync(n => n.Number == number, ct);
        note.FollowRefund(record, now);
        if (note.Status == CreditNoteStatus.Voided)
        {
            await _activity.RecordAsync(note.VoidedActivity(), ct);
        }
    }

    /// <summary>Stamps a check that changed nothing else and saves it, so the scheduled pass moves on to other refunds.</summary>
    /// <param name="record">The tracked pending record.</param>
    /// <returns>Where the record stands afterwards.</returns>
    private Task<PendingGatewayRefundStatus> MarkCheckedAsync(PendingGatewayRefund record)
    {
        record.MarkChecked(_clock.UtcNow);
        return SaveAsync(record);
    }

    /// <summary>Saves the staged changes of a check; a save that loses to a concurrent write is detached and left for the next check.</summary>
    /// <param name="record">The tracked pending record.</param>
    /// <returns>Where the record stands afterwards.</returns>
    private async Task<PendingGatewayRefundStatus> SaveAsync(PendingGatewayRefund record)
    {
        try
        {
            // Not the caller's token: the answer was read, and a completed refund means the money has left.
            await _context.SaveChangesAsync(CancellationToken.None);
        }
        catch (ConcurrencyConflictException ex)
        {
            // Another settler or a refund of the invoice saved first; the next check reads the record afresh.
            _context.DetachAll();
            _logger.LogInformation(
                ex, "Settling pending refund {PendingRefundId} met a concurrent write; it is checked again later.", record.Id);
            return PendingGatewayRefundStatus.Pending;
        }

        return record.Status;
    }

    /// <summary>
    /// Stages a completed refund on the invoice and the ledger and closes the record. A refund whose reference the invoice
    /// already holds only closes the record, so a repeat never records twice. While another refund of the invoice is waiting
    /// for its gateway the record only notes the check and is recorded by a later one; any other refusal of the invoice is
    /// final, so the record moves to <see cref="PendingGatewayRefundStatus.NeedsAttention"/> and staff are told.
    /// </summary>
    /// <param name="record">The tracked pending record.</param>
    /// <param name="now">The current moment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the outcome is staged.</returns>
    private async Task RecordCompletedAsync(PendingGatewayRefund record, DateTimeOffset now, CancellationToken ct)
    {
        var invoice = await _context.Invoices
            .Include(i => i.Items)
            .Include(i => i.Transactions)
            .FirstAsync(i => i.Id == record.InvoiceId, ct);

        var recorded = invoice.Transactions.Any(t =>
            t.Type == InvoiceTransactionType.Refund
            && t.Gateway == record.GatewayModuleId
            && t.TransactionId == record.GatewayReference);
        if (!recorded)
        {
            // AddRefund checks every rule before it changes the invoice, so a refusal leaves nothing staged on it.
            try
            {
                _context.Transactions.Add(invoice.AddRefund(
                    now, record.GatewayModuleId, record.GatewayReference, record.Amount, 0m, record.Notes,
                    addedToCredit: false, source: TransactionSource.GatewayRefund, gatewayOrderId: record.GatewayOrderId));
            }
            catch (DomainRuleException ex) when (ex.Code == BillingErrors.InvoiceRefundConflict)
            {
                // Another refund of the invoice is waiting for its gateway right now (its claim is in flight); that clears on
                // its own, so the next check records this one.
                record.MarkChecked(now);
                _logger.LogInformation(
                    ex, "Completed refund {PendingRefundId} of invoice {InvoiceId} waits for another refund to finish.",
                    record.Id, record.InvoiceId);
                return;
            }
            catch (DomainRuleException ex)
            {
                // The gateway paid the money out but the invoice will never take it as it stands: retrying cannot help, so
                // staff resolve it. The amount stays reserved, so the same money is not refunded again meanwhile.
                record.RequireAttention(ex.Message, now);
                _logger.LogError(
                    ex, "Completed refund {PendingRefundId} of invoice {InvoiceId} was paid out by {Module} but the invoice refused it ({Code}); it needs staff attention.",
                    record.Id, record.InvoiceId, record.GatewayModuleId, ex.Code);
                return;
            }
        }

        record.Complete(now);
        _logger.LogInformation(
            "Pending refund {PendingRefundId} of invoice {InvoiceId} was paid out and is recorded.", record.Id, record.InvoiceId);
    }

    /// <summary>
    /// Stamps the check of a pending refund whose settling failed unexpectedly, so a refund that fails every time does not
    /// keep its place at the head of the scheduled pass. A refund no longer pending, or a save that loses to a concurrent
    /// write, is left as it is.
    /// </summary>
    /// <param name="pendingRefundId">The id of the <see cref="PendingGatewayRefund"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the check is stamped.</returns>
    public async Task NoteFailedCheckAsync(int pendingRefundId, CancellationToken ct)
    {
        var record = await _context.PendingGatewayRefunds.FirstOrDefaultAsync(r => r.Id == pendingRefundId, ct);
        if (record is { IsPending: true })
        {
            await MarkCheckedAsync(record);
        }
    }

    /// <summary>Records a refund the plugin answered as pending, unless its refund id already has a record.</summary>
    /// <param name="draft">The record to add, not yet tracked.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record that holds the refund id: the new one, or the one an earlier attempt saved.</returns>
    public async Task<PendingGatewayRefund> FindOrStageAsync(PendingGatewayRefund draft, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var existing = await _context.PendingGatewayRefunds.FirstOrDefaultAsync(r => r.RefundId == draft.RefundId, ct);
        if (existing is not null)
        {
            return existing;
        }

        _context.PendingGatewayRefunds.Add(draft);
        return draft;
    }

    /// <summary>The claim link of an answer when the host may keep it, as text; otherwise <see langword="null"/>.</summary>
    /// <param name="result">The plugin's answer.</param>
    /// <returns>The link or <see langword="null"/>.</returns>
    public static string? AcceptableClaimUrl(PaymentRefundResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.State == PaymentRefundState.Pending
            && result.ClaimUrl is { } link
            && PaymentRefundResult.IsAcceptableClaimUrl(link)
                ? link.AbsoluteUri
                : null;
    }
}
