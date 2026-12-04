namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the staff alert about a gateway refund still waiting for its payout after an unusual time.</summary>
/// <param name="Invoice">The invoice, read as <c>{{ invoice.id }}</c>.</param>
/// <param name="Module">The payment plugin id, read as <c>{{ module }}</c>.</param>
/// <param name="Amount">The refund amount in the invoice currency, read as <c>{{ amount }}</c>.</param>
/// <param name="PendingHours">Whole hours the refund has been pending, read as <c>{{ pending_hours }}</c>.</param>
public sealed record PendingGatewayRefundOverdueAdminTemplateModel(
    InvoiceRefTemplateData Invoice, string Module, decimal Amount, int PendingHours) : EmailTemplateModel;
