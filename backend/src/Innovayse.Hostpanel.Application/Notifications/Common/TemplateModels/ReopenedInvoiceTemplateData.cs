namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>An invoice reopened because the gateway took its payment back, as the client email reads it.</summary>
/// <param name="Id">The invoice id, read as <c>id</c>.</param>
/// <param name="AmountDue">What the invoice owes again, read as <c>amount_due</c>.</param>
/// <param name="Currency">The ISO 4217 code the invoice is billed in, read as <c>currency</c>.</param>
/// <param name="Url">The absolute link to the invoice in the client area, read as <c>url</c>.</param>
public sealed record ReopenedInvoiceTemplateData(int Id, decimal AmountDue, string Currency, string Url);
