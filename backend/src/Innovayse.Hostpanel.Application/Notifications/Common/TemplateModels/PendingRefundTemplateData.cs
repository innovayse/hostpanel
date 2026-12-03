namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>A gateway refund that is not paid out yet (or ended), as the payer's refund emails read it.</summary>
/// <param name="InvoiceId">The invoice the refund is for, read as <c>invoice_id</c>.</param>
/// <param name="Amount">The refund amount, read as <c>amount</c>.</param>
/// <param name="Currency">The ISO 4217 code the invoice is billed in, read as <c>currency</c>.</param>
/// <param name="HasClaimUrl">Whether there is a claim link to show, read as <c>has_claim_url</c>.</param>
/// <param name="ClaimUrl">The https link the payee opens to receive the refund, empty when <paramref name="HasClaimUrl"/> is false, read as <c>claim_url</c>.</param>
/// <param name="InvoiceUrl">The absolute link to the invoice in the client area, read as <c>invoice_url</c>.</param>
public sealed record PendingRefundTemplateData(
    int InvoiceId, decimal Amount, string Currency, bool HasClaimUrl, string ClaimUrl, string InvoiceUrl);
