using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>The shape a name on a certificate must have: a public DNS host name in ASCII (an IDN in its punycode form), optionally a wildcard.</summary>
public static partial class CertificateNameRules
{
    /// <summary>The longest name, in characters.</summary>
    public const int MaxLength = 253;

    /// <summary>The prefix of a wildcard name.</summary>
    public const string WildcardPrefix = "*.";

    /// <summary>Normalizes a name the way it is compared and stored: trimmed, lower case, without a trailing dot.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The normalized name.</returns>
    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.Trim().TrimEnd('.').ToLowerInvariant();
    }

    /// <summary>Tells whether a normalized name is a wildcard name.</summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> for <c>*.example.com</c>.</returns>
    public static bool IsWildcard(string name) => name.StartsWith(WildcardPrefix, StringComparison.Ordinal);

    /// <summary>Tells whether a normalized name may go on a certificate.</summary>
    /// <param name="name">The name.</param>
    /// <param name="allowWildcard">Whether a leading <c>*.</c> is allowed.</param>
    /// <returns><see langword="true"/> when it is a host name of at least two labels, whose last label is not numeric.</returns>
    public static bool IsValid(string name, bool allowWildcard)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
        {
            return false;
        }

        var host = IsWildcard(name) ? (allowWildcard ? name[WildcardPrefix.Length..] : null) : name;
        if (host is null)
        {
            return false;
        }

        var labels = host.Split('.');
        return labels.Length >= 2 && labels.All(label => Label().IsMatch(label)) && !labels[^1].All(char.IsAsciiDigit);
    }

    /// <summary>Gets the name a wildcard covers the subdomains of, or the name itself.</summary>
    /// <param name="name">The normalized name.</param>
    /// <returns>The base name.</returns>
    public static string BaseName(string name) => IsWildcard(name) ? name[WildcardPrefix.Length..] : name;

    /// <summary>One DNS label: letters, digits and inner hyphens, 1 to 63 characters.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^(?!-)[a-z0-9-]{1,63}(?<!-)$", RegexOptions.CultureInvariant)]
    private static partial Regex Label();
}
