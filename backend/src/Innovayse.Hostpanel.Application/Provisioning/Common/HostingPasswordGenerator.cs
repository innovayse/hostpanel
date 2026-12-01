using System.Security.Cryptography;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The one source of the passwords the host sets on a hosting account or a virtual server on its own: the first password of a service
/// provisioned without one, and the root password of a server the client rebuilt or reset.
/// </summary>
public static class HostingPasswordGenerator
{
    /// <summary>Length, in bytes, of the random value a password is made from.</summary>
    private const int ByteLength = 12;

    /// <summary>Length, in characters, a password is truncated to.</summary>
    private const int Length = 16;

    /// <summary>Generates a cryptographically random password.</summary>
    /// <returns>A 16-character password string.</returns>
    public static string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(ByteLength);
        return Convert.ToBase64String(bytes).Replace("=", string.Empty, StringComparison.Ordinal)[..Length];
    }
}
