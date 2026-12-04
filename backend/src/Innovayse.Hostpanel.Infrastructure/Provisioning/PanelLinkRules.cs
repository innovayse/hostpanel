namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// The rules a link a plugin answered must meet before it is handed to a browser, whichever plugin issued it. A sign in link: a secure
/// address with no user info, on the server's own host. A console link: a secure address with no user info and a short, known life. A
/// plugin may check its link too, but the host never relies on it, so a link that points elsewhere (a phishing page, an internal
/// service) or that never expires is refused here for every plugin.
/// </summary>
public static class PanelLinkRules
{
    /// <summary>
    /// The longest a console address may stay valid, counted from the moment it is issued. A console address is a credential for a
    /// server, so one a platform leaves open for a day is refused rather than handed to a browser; a console session is opened at once.
    /// </summary>
    public static readonly TimeSpan MaxConsoleLifetime = TimeSpan.FromHours(1);

    /// <summary>Accepts a link only when it is an https address with no user info on one of the server's own hosts.</summary>
    /// <param name="link">The address the plugin answered.</param>
    /// <param name="ownHosts">The host names that belong to the server: the host the panel answers on and the host its API is dialled at.</param>
    /// <returns>The parsed address, or <see langword="null"/> when it breaks the rule.</returns>
    public static Uri? Accept(string? link, params string?[] ownHosts)
    {
        var uri = AcceptSecure(link);
        if (uri is null)
        {
            return null;
        }

        return ownHosts.Any(host => !string.IsNullOrEmpty(host) && string.Equals(host, uri.IdnHost, StringComparison.OrdinalIgnoreCase))
            ? uri
            : null;
    }

    /// <summary>
    /// Accepts a console address only when it is an https address with no user info that expires, and does so within
    /// <see cref="MaxConsoleLifetime"/>. It is not tied to the server's host: a platform serves its consoles from a host of its own
    /// (a console proxy, a cloud provider's endpoint), which is why the lifetime is what bounds it.
    /// </summary>
    /// <param name="url">The address the plugin answered.</param>
    /// <param name="expiresAt">When the plugin says the address stops working, or <see langword="null"/> when it does not say.</param>
    /// <param name="now">The current moment, against which the expiry is judged.</param>
    /// <returns>The parsed address, or <see langword="null"/> when it breaks a rule or has no usable expiry.</returns>
    public static Uri? AcceptConsole(string? url, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        return HasUsableConsoleExpiry(expiresAt, now) ? AcceptSecure(url) : null;
    }

    /// <summary>
    /// Tells whether a console (an address or an endpoint) expires in the future and within <see cref="MaxConsoleLifetime"/>. A console
    /// that never expires, or has already, is a credential nobody can bound, so it is never handed on.
    /// </summary>
    /// <param name="expiresAt">When the plugin says the console stops working, or <see langword="null"/> when it does not say.</param>
    /// <param name="now">The current moment, against which the expiry is judged.</param>
    /// <returns><see langword="true"/> when the expiry is present, in the future and not too far away.</returns>
    public static bool HasUsableConsoleExpiry(DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        return expiresAt is { } expiry && expiry > now && expiry - now <= MaxConsoleLifetime;
    }

    /// <summary>
    /// Accepts the address of a panel's own sign in page, which a person opens by hand: an absolute http or https address with no
    /// user info. It carries no credential and is never followed by the host, so it is not tied to the server's host the way a single
    /// sign on link is (a panel's public name may differ from the name the server is stored under).
    /// </summary>
    /// <param name="page">The address the plugin answered.</param>
    /// <returns>The parsed address, or <see langword="null"/> when it breaks the rule.</returns>
    public static Uri? AcceptLoginPage(string? page)
    {
        return Uri.TryCreate(page, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.UserInfo.Length == 0
                ? uri
                : null;
    }

    /// <summary>The rule every link that carries a credential shares: an absolute https address with no user info.</summary>
    /// <param name="link">The address the plugin answered.</param>
    /// <returns>The parsed address, or <see langword="null"/> when it breaks the rule.</returns>
    private static Uri? AcceptSecure(string? link)
    {
        return Uri.TryCreate(link, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0
                ? uri
                : null;
    }
}
