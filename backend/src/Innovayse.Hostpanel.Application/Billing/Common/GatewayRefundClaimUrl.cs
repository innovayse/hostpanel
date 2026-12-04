using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// The one rule for a gateway refund's claim link before the host shows it: an absolute HTTPS link without user info
/// and within <c>PendingGatewayRefund.MaxClaimUrlLength</c>. Applied again when a stored link is served, so a row that
/// predates the rule or was written by another path can never put an unsafe link in front of a client.
/// </summary>
public static class GatewayRefundClaimUrl
{
    /// <summary>The link as text when the host may show it; otherwise <see langword="null"/>.</summary>
    /// <param name="stored">The stored link, or <see langword="null"/>.</param>
    /// <returns>The normalised absolute link or <see langword="null"/>.</returns>
    public static string? Acceptable(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)
            || !Uri.TryCreate(stored, UriKind.Absolute, out var link)
            || !PaymentRefundResult.IsAcceptableClaimUrl(link))
        {
            return null;
        }

        return link.AbsoluteUri;
    }
}
