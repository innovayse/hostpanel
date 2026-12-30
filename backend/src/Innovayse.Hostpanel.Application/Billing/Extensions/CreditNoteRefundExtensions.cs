using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>Moves a gateway refund note along with the refund it was issued for, and words the voiding of a note.</summary>
public static class CreditNoteRefundExtensions
{
    /// <summary>
    /// Applies the outcome of a pending refund to its note: a refund that was paid out applies the note, also when the invoice
    /// refused to record it, because the client has the money; one that ended without a payout voids it; a pending one leaves it.
    /// </summary>
    /// <param name="note">The issued gateway refund note.</param>
    /// <param name="refund">The refund it was issued for.</param>
    /// <param name="now">The current moment (UTC).</param>
    public static void FollowRefund(this CreditNote note, PendingGatewayRefund refund, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(refund);

        switch (refund.Status)
        {
            case PendingGatewayRefundStatus.Completed or PendingGatewayRefundStatus.NeedsAttention:
                note.MarkApplied(now, refund.GatewayReference);
                break;
            case PendingGatewayRefundStatus.Failed:
                note.VoidUnpaidRefund(now);
                break;
            default:
                break;
        }
    }

    /// <summary>The activity log line of a voided note, the same whoever voided it.</summary>
    /// <param name="note">The voided note.</param>
    /// <returns>The line.</returns>
    public static ActivityLogEntry VoidedActivity(this CreditNote note)
    {
        ArgumentNullException.ThrowIfNull(note);

        return new ActivityLogEntry(note.ClientId, $"Voided Credit Note {note.Number} - Invoice ID: {note.InvoiceId} - Amount: {note.Total}");
    }
}
