namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the staff alert about a gateway refund the gateway paid out but the invoice refused to record.</summary>
/// <param name="Invoice">The invoice, read as <c>{{ invoice.id }}</c>.</param>
/// <param name="Module">The payment plugin id, read as <c>{{ module }}</c>.</param>
/// <param name="Amount">The refund amount in the invoice currency, read as <c>{{ amount }}</c>.</param>
/// <param name="Reason">Why the invoice refused it, read as <c>{{ reason }}</c>.</param>
public sealed record PendingGatewayRefundAttentionAdminTemplateModel(
    InvoiceRefTemplateData Invoice, string Module, decimal Amount, string Reason) : EmailTemplateModel;
