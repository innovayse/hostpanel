using System.Linq.Expressions;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing;

/// <summary>
/// A gateway refund the payment plugin accepted but has not paid out yet, for example one the payee still has to claim.
/// While it is <see cref="PendingGatewayRefundStatus.Pending"/> its amount is reserved, so the same money is never
/// refunded twice, and the host asks the plugin about it again (on a schedule, and when the plugin asks the host to read
/// the order) until it is completed, when the refund is recorded on the invoice and the ledger in the same save, or
/// failed, when the reservation is released. Stored in the <c>PendingGatewayRefunds</c> table. Generic: it names no
/// gateway and holds only the plugin's own reference and an optional link for the payee.
/// </summary>
public sealed class PendingGatewayRefund : BaseEntity, IAggregateRoot
{
    /// <summary>The longest module id, order id or transaction id the table holds, in characters.</summary>
    public const int MaxLength = 200;

    /// <summary>The longest refund id the SDK allows, in characters.</summary>
    public const int MaxRefundIdLength = 64;

    /// <summary>The longest gateway reference the SDK allows, in characters.</summary>
    public const int MaxReferenceLength = 256;

    /// <summary>The longest claim link the SDK allows, in characters.</summary>
    public const int MaxClaimUrlLength = 2048;

    /// <summary>The longest operator note kept with the refund, in characters.</summary>
    public const int MaxNotesLength = 2000;

    /// <summary>The longest reason kept with a refund that needs staff attention, in characters.</summary>
    public const int MaxAttentionReasonLength = 1000;

    /// <summary>Gets the invoice the refund is for.</summary>
    public int InvoiceId { get; private set; }

    /// <summary>Gets the id of the payment plugin that refunds.</summary>
    public string GatewayModuleId { get; private set; } = string.Empty;

    /// <summary>Gets the gateway-side order the money was paid on.</summary>
    public string GatewayOrderId { get; private set; } = string.Empty;

    /// <summary>Gets the host's stable refund id, the gateway's idempotency key; unique.</summary>
    public string RefundId { get; private set; } = string.Empty;

    /// <summary>Gets the amount refunded, in the invoice currency.</summary>
    public decimal Amount { get; private set; }

    /// <summary>Gets the amount refunded in minor units of the currency the gateway session charged, exactly as the plugin was asked.</summary>
    public long AmountMinor { get; private set; }

    /// <summary>Gets what was already refunded through the gateway order when the refund started (ledger and pending refunds), in the same minor units as <see cref="AmountMinor"/>.</summary>
    public long AlreadyRefundedMinor { get; private set; }

    /// <summary>Gets the transaction id the plugin reported when the payment became paid, or <see langword="null"/>.</summary>
    public string? PaymentTransactionId { get; private set; }

    /// <summary>Gets the plugin's reference of the refund.</summary>
    public string GatewayReference { get; private set; } = string.Empty;

    /// <summary>Gets the link the payee opens to receive the refund, or <see langword="null"/> when there is none.</summary>
    public string? ClaimUrl { get; private set; }

    /// <summary>Gets the operator's notes, written to the ledger row once the refund completes.</summary>
    public string? Notes { get; private set; }

    /// <summary>Gets where the refund stands.</summary>
    public PendingGatewayRefundStatus Status { get; private set; }

    /// <summary>Gets when the refund was started (UTC).</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets when the plugin was last asked about the refund (UTC), or <see langword="null"/> if never.</summary>
    public DateTimeOffset? CheckedAt { get; private set; }

    /// <summary>Gets when the refund reached a final status (UTC), or <see langword="null"/> while it is pending.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>
    /// Gets why the refund needs staff attention, or <see langword="null"/> unless the status is
    /// <see cref="PendingGatewayRefundStatus.NeedsAttention"/>.
    /// </summary>
    public string? AttentionReason { get; private set; }

    /// <summary>
    /// Gets the number of the credit note issued for this refund, or <see langword="null"/> when it has none. The note is applied
    /// or voided with the outcome of the refund.
    /// </summary>
    public string? CreditNoteNumber { get; private set; }

    /// <summary>Gets when staff were told the refund has been pending for too long (UTC), or <see langword="null"/> if never.</summary>
    public DateTimeOffset? OverdueAlertedAt { get; private set; }

    /// <summary>Gets whether the refund is still waiting for the gateway, so it is checked again.</summary>
    public bool IsPending => Status == PendingGatewayRefundStatus.Pending;

    /// <summary>Gets whether the refund's amount is reserved on the invoice; the in-memory form of <see cref="ReservesAmount"/>.</summary>
    public bool HoldsReservation =>
        Status is PendingGatewayRefundStatus.Pending or PendingGatewayRefundStatus.NeedsAttention;

    /// <summary>
    /// Gets the filter that keeps the refunds whose amount is reserved on the invoice: the ones still waiting for the gateway
    /// and the ones the gateway paid out but the invoice could not record, since that money has left too.
    /// </summary>
    public static Expression<Func<PendingGatewayRefund, bool>> ReservesAmount =>
        r => r.Status == PendingGatewayRefundStatus.Pending || r.Status == PendingGatewayRefundStatus.NeedsAttention;

    /// <summary>EF Core constructor.</summary>
    private PendingGatewayRefund()
    {
    }

    /// <summary>Records a refund the plugin answered as pending.</summary>
    /// <param name="invoiceId">The invoice the refund is for.</param>
    /// <param name="gatewayModuleId">The plugin id.</param>
    /// <param name="gatewayOrderId">The gateway-side order.</param>
    /// <param name="refundId">The host's stable refund id.</param>
    /// <param name="amount">The amount in the invoice currency; positive.</param>
    /// <param name="amountMinor">The amount in minor units; positive.</param>
    /// <param name="alreadyRefundedMinor">What the ledger held as refunded through the order; zero or more.</param>
    /// <param name="paymentTransactionId">The plugin's own payment transaction id, or <see langword="null"/>.</param>
    /// <param name="gatewayReference">The plugin's reference of the refund.</param>
    /// <param name="claimUrl">The link for the payee, already checked by the caller, or <see langword="null"/>.</param>
    /// <param name="notes">The operator's notes, or <see langword="null"/>.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>The pending refund.</returns>
    /// <exception cref="ArgumentException">A required text is empty or a value is out of range.</exception>
    public static PendingGatewayRefund Create(
        int invoiceId,
        string gatewayModuleId,
        string gatewayOrderId,
        string refundId,
        decimal amount,
        long amountMinor,
        long alreadyRefundedMinor,
        string? paymentTransactionId,
        string gatewayReference,
        string? claimUrl,
        string? notes,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(invoiceId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(alreadyRefundedMinor);

        var refund = new PendingGatewayRefund
        {
            InvoiceId = invoiceId,
            GatewayModuleId = Required(gatewayModuleId, MaxLength),
            GatewayOrderId = Required(gatewayOrderId, MaxLength),
            RefundId = Required(refundId, MaxRefundIdLength),
            Amount = amount,
            AmountMinor = amountMinor,
            AlreadyRefundedMinor = alreadyRefundedMinor,
            PaymentTransactionId = Optional(paymentTransactionId, MaxLength),
            GatewayReference = Required(gatewayReference, MaxReferenceLength),
            ClaimUrl = Optional(claimUrl, MaxClaimUrlLength),
            Notes = notes is { Length: > MaxNotesLength } ? notes[..MaxNotesLength] : notes,
            Status = PendingGatewayRefundStatus.Pending,
            CreatedAt = now,
        };

        refund.AddDomainEvent(() => new PendingGatewayRefundCreatedEvent(refund.Id, invoiceId, amount, refund.ClaimUrl) { OccurredAt = now });
        return refund;
    }

    /// <summary>Notes that the plugin still answers pending, keeping the newest link it gave.</summary>
    /// <param name="claimUrl">The link the plugin answered now, already checked, or <see langword="null"/> to keep the old one.</param>
    /// <param name="now">The current moment (UTC).</param>
    public void StillPending(string? claimUrl, DateTimeOffset now)
    {
        EnsurePending();
        CheckedAt = now;
        if (Optional(claimUrl, MaxClaimUrlLength) is { } link)
        {
            ClaimUrl = link;
        }
    }

    /// <summary>Notes that the refund was looked at without a change of status, so the scheduled pass moves on to others.</summary>
    /// <param name="now">The current moment (UTC).</param>
    public void MarkChecked(DateTimeOffset now)
    {
        EnsurePending();
        CheckedAt = now;
    }

    /// <summary>
    /// Records the credit note issued for this refund. Saved with the note, it changes this row, so a check that settles the
    /// refund at the same moment loses on the row's concurrency token and finds the note when it runs again.
    /// </summary>
    /// <param name="number">The note's number.</param>
    public void CoverWithCreditNote(string number)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number.Length, CreditNote.MaxNumberLength);
        CreditNoteNumber = number;
    }

    /// <summary>
    /// Moves a refund the gateway paid out but the invoice refused to record to <see cref="PendingGatewayRefundStatus.NeedsAttention"/>:
    /// it is no longer checked automatically, its amount stays reserved and staff are told.
    /// </summary>
    /// <param name="reason">Why the invoice refused it; trimmed to <see cref="MaxAttentionReasonLength"/>.</param>
    /// <param name="now">The current moment (UTC).</param>
    public void RequireAttention(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        EnsurePending();
        Status = PendingGatewayRefundStatus.NeedsAttention;
        var kept = reason.Length > MaxAttentionReasonLength ? reason[..MaxAttentionReasonLength] : reason;
        AttentionReason = kept;
        CheckedAt = now;
        AddDomainEvent(() => new PendingGatewayRefundNeedsAttentionEvent(
            Id, InvoiceId, Amount, GatewayModuleId, kept) { OccurredAt = now });
    }

    /// <summary>
    /// Tells staff, once, that the refund has been waiting for its gateway for an unusual time. A refund already alerted
    /// about, or no longer pending, is left alone.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> when the alert was raised now.</returns>
    public bool AlertOverdue(DateTimeOffset now)
    {
        if (!IsPending || OverdueAlertedAt is not null)
        {
            return false;
        }

        OverdueAlertedAt = now;
        var pendingHours = (int)Math.Max(0, (now - CreatedAt).TotalHours);
        AddDomainEvent(() => new PendingGatewayRefundOverdueEvent(
            Id, InvoiceId, Amount, GatewayModuleId, pendingHours) { OccurredAt = now });
        return true;
    }

    /// <summary>Marks the refund paid out. The caller records it on the invoice in the same save.</summary>
    /// <param name="now">The current moment (UTC).</param>
    public void Complete(DateTimeOffset now)
    {
        EnsurePending();
        Status = PendingGatewayRefundStatus.Completed;
        CheckedAt = now;
        ResolvedAt = now;
        AddDomainEvent(() => new PendingGatewayRefundCompletedEvent(Id, InvoiceId, Amount) { OccurredAt = now });
    }

    /// <summary>Marks the refund ended without paying out; its reservation is released.</summary>
    /// <param name="now">The current moment (UTC).</param>
    public void Fail(DateTimeOffset now)
    {
        EnsurePending();
        Status = PendingGatewayRefundStatus.Failed;
        CheckedAt = now;
        ResolvedAt = now;
        AddDomainEvent(() => new PendingGatewayRefundFailedEvent(Id, InvoiceId, Amount) { OccurredAt = now });
    }

    /// <summary>Throws unless the refund is still pending; a final status never changes.</summary>
    private void EnsurePending()
    {
        if (!IsPending)
        {
            throw new InvalidOperationException($"Pending gateway refund {Id} is already {Status}.");
        }
    }

    /// <summary>Checks a required text.</summary>
    /// <param name="value">The text to check.</param>
    /// <param name="max">The longest allowed length.</param>
    /// <returns>The same text, once checked.</returns>
    private static string Required(string value, int max)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, max);
        return value;
    }

    /// <summary>Checks an optional text; an empty one is stored as <see langword="null"/>.</summary>
    /// <param name="value">The text.</param>
    /// <param name="max">The longest allowed length.</param>
    /// <returns>The text or <see langword="null"/>.</returns>
    private static string? Optional(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, max);
        return value;
    }
}
