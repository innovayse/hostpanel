namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>
/// The one definition of what a server's webmail address may be. Create and update both validate through it. The address is
/// shown to clients as a link they type a mailbox password behind, so it must be an absolute https address without credentials.
/// </summary>
public static class ServerWebmailAddressRules
{
    /// <summary>Longest a webmail address may be: the size of the column that stores it.</summary>
    public const int MaxLength = 500;

    /// <summary>The start every webmail address has.</summary>
    private const string SecurePrefix = "https://";

    /// <summary>
    /// Tells whether an address may be offered to clients. Spaces around it are ignored, as the server entity trims what it stores.
    /// </summary>
    /// <param name="value">The address as typed, or <see langword="null"/> or blank for none.</param>
    /// <returns><see langword="true"/> when the address is blank or an absolute https address without credentials.</returns>
    public static bool IsWellFormed(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var address = value.Trim();
        return address.Length <= MaxLength
            && address.StartsWith(SecurePrefix, StringComparison.OrdinalIgnoreCase)
            && Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.UserInfo.Length == 0;
    }
}
