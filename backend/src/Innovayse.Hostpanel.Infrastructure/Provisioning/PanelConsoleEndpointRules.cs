using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using AppProtocol = Innovayse.Hostpanel.Application.Provisioning.Common.Enums.VirtualServerConsoleProtocol;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// The rules a console endpoint a plugin answered must meet before its host, port and password are handed to a browser, whichever
/// plugin issued it. The host names a machine to connect to, so it is a bare host name or IP address (never an address with a scheme,
/// a path or user info); the port is a TCP port; the password is one line of printable text of a sane size. The same life cap as a
/// console address applies, see <see cref="PanelLinkRules.HasUsableConsoleExpiry"/>.
/// </summary>
public static class PanelConsoleEndpointRules
{
    /// <summary>Longest a host name may be, as DNS allows it.</summary>
    public const int MaxHostLength = 253;

    /// <summary>Longest a console password may be; far above any platform's, so a longer one is a fault and not a credential.</summary>
    public const int MaxPasswordLength = 512;

    /// <summary>Accepts an endpoint only when its protocol, host, port, password and expiry all pass the rules above.</summary>
    /// <param name="endpoint">The endpoint the plugin answered.</param>
    /// <param name="expiresAt">When the plugin says the endpoint stops working, or <see langword="null"/> when it does not say.</param>
    /// <param name="now">The current moment, against which the expiry is judged.</param>
    /// <returns>The endpoint the host may hand on, or <see langword="null"/> when it breaks a rule.</returns>
    public static VirtualServerConsoleEndpointDto? Accept(VirtualServerConsoleEndpoint? endpoint, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (endpoint is null || !PanelLinkRules.HasUsableConsoleExpiry(expiresAt, now))
        {
            return null;
        }

        var protocol = endpoint.Protocol switch
        {
            VirtualServerConsoleProtocol.Vnc => AppProtocol.Vnc,
            VirtualServerConsoleProtocol.Serial => AppProtocol.Serial,
            VirtualServerConsoleProtocol.Web => AppProtocol.Web,
            _ => (AppProtocol?)null,
        };
        if (protocol is null || !IsHost(endpoint.Host) || endpoint.Port is < 1 or > 65535 || !IsPassword(endpoint.Password))
        {
            return null;
        }

        return new VirtualServerConsoleEndpointDto(
            protocol.Value, endpoint.Host.Trim(), endpoint.Port, string.IsNullOrEmpty(endpoint.Password) ? null : endpoint.Password);
    }

    /// <summary>Tells whether the text is a bare DNS host name or an IP address.</summary>
    /// <param name="host">The host the plugin answered.</param>
    /// <returns><see langword="true"/> when it is one.</returns>
    private static bool IsHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        var trimmed = host.Trim();
        return trimmed.Length <= MaxHostLength
            && Uri.CheckHostName(trimmed) is UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6;
    }

    /// <summary>Tells whether the password is absent or one line of printable text no longer than <see cref="MaxPasswordLength"/>.</summary>
    /// <param name="password">The password the plugin answered.</param>
    /// <returns><see langword="true"/> when it passes.</returns>
    private static bool IsPassword(string? password)
    {
        return string.IsNullOrEmpty(password)
            || (password.Length <= MaxPasswordLength && !password.Any(char.IsControl));
    }
}
