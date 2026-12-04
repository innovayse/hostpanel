namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the <c>pending-gateway-refund-failed</c> client email.</summary>
/// <param name="Refund">The refund, read as <c>{{ refund.* }}</c>.</param>
public sealed record PendingGatewayRefundFailedTemplateModel(PendingRefundTemplateData Refund) : EmailTemplateModel;
