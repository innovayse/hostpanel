using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>Where a hosted-gateway payment stands once the backend has asked the gateway.</summary>
/// <param name="State">The completion state.</param>
/// <param name="FailureReason">
/// Why the gateway did not take the latest attempt, in gateway-neutral terms the client page turns into a sentence in the
/// client's language; null when the payment is paid or the gateway gave no reason. Never the gateway's own text.
/// </param>
public sealed record GatewayCompletionDto(GatewayCompletionState State, GatewayFailureReason? FailureReason = null);
