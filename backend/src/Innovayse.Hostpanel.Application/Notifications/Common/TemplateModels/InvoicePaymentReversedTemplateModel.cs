namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the <c>invoice-payment-reversed</c> client email.</summary>
/// <param name="Invoice">The reopened invoice, read as <c>{{ invoice.* }}</c>; its link is where the client pays it again.</param>
public sealed record InvoicePaymentReversedTemplateModel(ReopenedInvoiceTemplateData Invoice) : EmailTemplateModel;
