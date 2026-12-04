using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The random values and hashes of an external sign-in attempt, in one place.</summary>
public static class ExternalSignInSecrets
{
    /// <summary>The bytes of every random value.</summary>
    private const int RandomBytes = 32;

    /// <summary>Makes an unguessable value: 32 random bytes, base64url without padding.</summary>
    /// <returns>The value.</returns>
    public static string NewValue()
    {
        return Base64Url(RandomNumberGenerator.GetBytes(RandomBytes));
    }

    /// <summary>The hex SHA-256 hash a value is stored and looked up by.</summary>
    /// <param name="value">The value.</param>
    /// <returns>64 lower-case hex characters.</returns>
    public static string Hash(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    /// <summary>The PKCE S256 challenge of a verifier: base64url of its SHA-256.</summary>
    /// <param name="verifier">The verifier.</param>
    /// <returns>The challenge.</returns>
    public static string Challenge(string verifier)
    {
        ArgumentNullException.ThrowIfNull(verifier);
        return Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    }

    /// <summary>Compares two hex hashes in constant time.</summary>
    /// <param name="left">One hash.</param>
    /// <param name="right">The other hash.</param>
    /// <returns><see langword="true"/> when they are equal.</returns>
    public static bool HashesEqual(string left, string right)
    {
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));
    }

    /// <summary>Base64url without padding.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The text.</returns>
    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
