using Innovayse.Hostpanel.Domain.Settings;

namespace Innovayse.Hostpanel.Domain.Tests.Settings;

/// <summary>The hosting setting vocabulary.</summary>
public sealed class HostingSettingKeysTests
{
    /// <summary>Zone lists are accepted one per line or comma separated; anything that is not a list of names is refused.</summary>
    /// <param name="value">The value as typed.</param>
    /// <param name="ok">Whether it is accepted.</param>
    [Theory]
    [InlineData("sites.example.net", true)]
    [InlineData("sites.example.net\nEU.sites.example.net.", true)]
    [InlineData("a.example.net, b.example.org", true)]
    [InlineData("example", false)]
    [InlineData("*.sites.example.net", false)]
    [InlineData("https://sites.example.net", false)]
    [InlineData(".sites.example.net", false)]
    public void Pattern_AcceptsOnlyListsOfDomainNames(string value, bool ok)
    {
        HostingSettingKeys.Patterns[HostingSettingKeys.SharedZones].Regex.IsMatch(value).Should().Be(ok);
    }

    /// <summary>Parsing lower-cases, drops a trailing dot and repeats.</summary>
    [Fact]
    public void ParseZones_NormalisesTheList()
    {
        HostingSettingKeys.ParseZones(" Sites.Example.net.\r\nsites.example.net, eu.example.net ")
            .Should().Equal("sites.example.net", "eu.example.net");
    }

    /// <summary>An empty value means no zone, and may be saved.</summary>
    [Fact]
    public void Empty_IsNoZone()
    {
        HostingSettingKeys.ParseZones(string.Empty).Should().BeEmpty();
        HostingSettingKeys.AllowsEmpty(HostingSettingKeys.SharedZones).Should().BeTrue();
    }
}
