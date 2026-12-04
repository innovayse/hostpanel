namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the <c>pending-gateway-refund-completed</c> client email.</summary>
/// <param name="Refund">The refund, read as <c>{{ refund.* }}</c>.</param>
public sealed record PendingGatewayRefundCompletedTemplateModel(PendingRefundTemplateData Refund) : EmailTemplateModel;
