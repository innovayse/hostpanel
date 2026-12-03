using Innovayse.Hostpanel.Application.Common.Settings;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>
/// The provider callback address. The client portal owns the browser session, so the provider returns to the portal's
/// server route, which completes the attempt through <c>POST /api/auth/external/{provider}/complete</c>.
/// </summary>
public static class ExternalSignInPaths
{
    /// <summary>The callback address the operator registers at the provider.</summary>
    /// <param name="portal">The client portal options (its public base URL).</param>
    /// <param name="providerKey">The provider key.</param>
    /// <returns>The absolute callback address.</returns>
    public static Uri Callback(ClientPortalOptions portal, string providerKey)
    {
        ArgumentNullException.ThrowIfNull(portal);
        return new Uri($"{portal.BaseUrl.TrimEnd('/')}/api/portal/auth/external/{Uri.EscapeDataString(providerKey)}/callback");
    }
}
