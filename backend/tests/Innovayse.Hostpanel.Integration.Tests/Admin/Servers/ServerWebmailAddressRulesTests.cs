using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Integration.Tests.Admin.Servers;

/// <summary>
/// <see cref="ServerWebmailAddressRules"/>: blank offers no link, an absolute https address is taken, anything else is
/// refused. No container or database.
/// </summary>
public sealed class ServerWebmailAddressRulesTests
{
    /// <summary>Blank and an absolute https address, with or without a port and a path, are accepted.</summary>
    /// <param name="value">The address as typed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("https://panel.example.com/webmail/")]
    [InlineData(" https://webmail.example.com:8443 ")]
    public void IsWellFormed_AcceptsBlankAndASecureAddress(string? value)
    {
        ServerWebmailAddressRules.IsWellFormed(value).Should().BeTrue();
    }

    /// <summary>A plain http address, another scheme, a bare host name and credentials in the address are refused.</summary>
    /// <param name="value">The address as typed.</param>
    [Theory]
    [InlineData("http://panel.example.com/webmail/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("panel.example.com/webmail/")]
    [InlineData("/webmail/")]
    [InlineData("https://")]
    [InlineData("https://user:secret@panel.example.com/")]
    public void IsWellFormed_RefusesAnythingElse(string value)
    {
        ServerWebmailAddressRules.IsWellFormed(value).Should().BeFalse();
    }

    /// <summary>An address longer than the column is refused.</summary>
    [Fact]
    public void IsWellFormed_RefusesAnAddressOverTheLimit()
    {
        var address = "https://example.com/" + new string('a', ServerWebmailAddressRules.MaxLength);

        ServerWebmailAddressRules.IsWellFormed(address).Should().BeFalse();
    }
}
