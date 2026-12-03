namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>The credit note issued for one refund, as much of it as the refund entry of a billing document needs.</summary>
/// <param name="CreditNoteId">The credit note.</param>
/// <param name="SubTotal">The note's amount before tax.</param>
/// <param name="Tax">The note's tax.</param>
/// <param name="Total">The note's total, <c>SubTotal + Tax</c>.</param>
public sealed record BillingRefundNote(int CreditNoteId, decimal SubTotal, decimal Tax, decimal Total);
