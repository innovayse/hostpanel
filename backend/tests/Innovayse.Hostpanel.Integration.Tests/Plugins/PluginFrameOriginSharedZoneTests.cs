using Innovayse.Hostpanel.Application.Plugins.Common;

namespace Innovayse.Hostpanel.Integration.Tests.Plugins;

/// <summary>The named hosts <see cref="PluginFrameOrigin.FromSubdomains(string, IReadOnlyList{string}, IReadOnlyCollection{string})"/> frames under a shared zone.</summary>
public sealed class PluginFrameOriginSharedZoneTests
{
    /// <summary>Without a shared zone a label stays a subdomain of the domain.</summary>
    [Fact]
    public void FromSubdomains_WithoutZones_FramesTheSubdomain()
    {
        PluginFrameOrigin.FromSubdomains("shop.sites.example.net", ["stage"], [])
            .Should().Equal("https://stage.shop.sites.example.net");
    }

    /// <summary>Under a shared zone the sibling is framed too, after the subdomain a site set up earlier still uses.</summary>
    [Fact]
    public void FromSubdomains_UnderASharedZone_AlsoFramesTheSibling()
    {
        PluginFrameOrigin.FromSubdomains("www.shop.sites.example.net", ["stage"], ["sites.example.net"])
            .Should().Equal("https://stage.shop.sites.example.net", "https://shop-stage.sites.example.net");
    }

    /// <summary>A domain deeper than one label under the zone gets no sibling.</summary>
    [Fact]
    public void FromSubdomains_DeeperThanOneLabel_FramesOnlyTheSubdomain()
    {
        PluginFrameOrigin.FromSubdomains("a.shop.sites.example.net", ["stage"], ["sites.example.net"])
            .Should().Equal("https://stage.a.shop.sites.example.net");
    }
}
