using Innovayse.Hostpanel.Infrastructure.Provisioning;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="PanelLinkRules"/>: the one rule a link a plugin answered meets before it reaches a browser, for every plugin: a sign in link, a sign in page and a console address.
/// </summary>
public sealed class PanelLinkRulesTests
{
    /// <summary>A secure address on the server's host passes, whatever the letter case of the host or the port.</summary>
    [Fact]
    public void Accept_HttpsOnTheServersHost_Passes()
    {
        var link = PanelLinkRules.Accept("https://Panel.Example.Test:8443/login?t=abc", "panel.example.test");

        link.Should().NotBeNull();
        link!.Port.Should().Be(8443);
    }

    /// <summary>The host the API is dialled at counts as the server's own too.</summary>
    [Fact]
    public void Accept_TheApiHost_Passes()
    {
        PanelLinkRules.Accept("https://api.example.test/login", "panel.example.test", "api.example.test").Should().NotBeNull();
    }

    /// <summary>A link on another host, over plain http, with user info or not an address at all is refused, and an empty host list refuses everything.</summary>
    /// <param name="link">The link the plugin answered.</param>
    [Theory]
    [InlineData("http://panel.example.test/login")]
    [InlineData("https://user:pass@panel.example.test/login")]
    [InlineData("https://user@panel.example.test/login")]
    [InlineData("https://elsewhere.example.test/login")]
    [InlineData("https://panel.example.test.evil.example/login")]
    [InlineData("//panel.example.test/login")]
    [InlineData("not a link")]
    [InlineData("")]
    [InlineData(null)]
    public void Accept_AnythingElse_IsRefused(string? link)
    {
        PanelLinkRules.Accept(link, "panel.example.test", null).Should().BeNull();
        PanelLinkRules.Accept("https://panel.example.test/login").Should().BeNull();
    }

    /// <summary>A panel's own sign in page passes on any host, over http or https, because a person opens it by hand.</summary>
    /// <param name="page">The sign in page the plugin answered.</param>
    [Theory]
    [InlineData("https://panel.example.test:8083/login/")]
    [InlineData("http://panel.example.test:8080/")]
    [InlineData("https://other.example.test/login")]
    public void AcceptLoginPage_WebAddress_Passes(string page)
    {
        PanelLinkRules.AcceptLoginPage(page).Should().NotBeNull();
    }

    /// <summary>A sign in page that is not an absolute web address, or carries user info, is refused.</summary>
    /// <param name="page">The sign in page the plugin answered.</param>
    [Theory]
    [InlineData("ftp://panel.example.test/login")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/login")]
    [InlineData("https://user:pass@panel.example.test/login")]
    [InlineData("")]
    [InlineData(null)]
    public void AcceptLoginPage_AnythingElse_IsRefused(string? page)
    {
        PanelLinkRules.AcceptLoginPage(page).Should().BeNull();
    }

    /// <summary>The moment the console tests judge an expiry against.</summary>
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A secure console address that expires within the cap passes on any host, whatever the port or query.</summary>
    /// <param name="url">The address the plugin answered.</param>
    /// <param name="minutes">Minutes from now it expires.</param>
    [Theory]
    [InlineData("https://console.example.test/vnc?token=abc", 1)]
    [InlineData("https://other.example.org:8443/session/xyz", 30)]
    [InlineData("https://console.example.test/vnc", 60)]
    public void AcceptConsole_SecureAndShortLived_Passes(string url, int minutes)
    {
        var link = PanelLinkRules.AcceptConsole(url, Now.AddMinutes(minutes), Now);

        link.Should().NotBeNull();
        link!.AbsoluteUri.Should().Be(new Uri(url).AbsoluteUri);
    }

    /// <summary>A console address that is not https, carries user info or is not an address is refused, however soon it expires.</summary>
    /// <param name="url">The address the plugin answered.</param>
    [Theory]
    [InlineData("http://console.example.test/vnc")]
    [InlineData("https://user:pass@console.example.test/vnc")]
    [InlineData("https://user@console.example.test/vnc")]
    [InlineData("wss://console.example.test/vnc")]
    [InlineData("//console.example.test/vnc")]
    [InlineData("/vnc")]
    [InlineData("not a link")]
    [InlineData("")]
    [InlineData(null)]
    public void AcceptConsole_AnythingButASecureAddress_IsRefused(string? url)
    {
        PanelLinkRules.AcceptConsole(url, Now.AddMinutes(5), Now).Should().BeNull();
    }

    /// <summary>A console address with no expiry, one already past, one exactly now or one beyond the cap is refused.</summary>
    /// <param name="seconds">Seconds from now it expires, or <see langword="null"/> for no expiry.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(-3600)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(3601)]
    [InlineData(86_400)]
    public void AcceptConsole_NoExpiryAnExpiredOneOrATooLongOne_IsRefused(int? seconds)
    {
        PanelLinkRules.AcceptConsole("https://console.example.test/vnc", seconds is { } s ? Now.AddSeconds(s) : null, Now).Should().BeNull();
    }

    /// <summary>The cap is one hour, to the second.</summary>
    [Fact]
    public void MaxConsoleLifetime_IsOneHour()
    {
        PanelLinkRules.MaxConsoleLifetime.Should().Be(TimeSpan.FromHours(1));
        PanelLinkRules.AcceptConsole("https://console.example.test/vnc", Now + PanelLinkRules.MaxConsoleLifetime, Now).Should().NotBeNull();
        PanelLinkRules.AcceptConsole("https://console.example.test/vnc", Now + PanelLinkRules.MaxConsoleLifetime + TimeSpan.FromTicks(1), Now).Should().BeNull();
    }
}
