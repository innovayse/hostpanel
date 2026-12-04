using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>Where an order's hosted-gateway payment stands, with the order's number for the return page.</summary>
/// <param name="State">The completion state.</param>
/// <param name="OrderNumber">The order's formatted number, for example <c>ORD-0042</c>, so the page never builds it.</param>
/// <param name="FailureReason">Why the gateway did not take the latest attempt; null when paid or not reported. See <see cref="Billing.Common.GatewayCompletionDto"/>.</param>
public sealed record OrderGatewayCompletionDto(GatewayCompletionState State, string OrderNumber, GatewayFailureReason? FailureReason = null);
