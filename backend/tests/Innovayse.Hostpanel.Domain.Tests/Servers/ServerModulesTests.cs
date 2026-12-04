using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Domain.Tests.Servers;

/// <summary>
/// <see cref="ServerModules"/>: the host lists no control panel of its own, the ids it still names are spelled exactly as stored
/// rows hold them, and two ids are the same module when they match ignoring case, the one comparison every caller uses.
/// </summary>
public sealed class ServerModulesTests
{
    /// <summary>The catalog lists only the unorderable Linux module without a plugin, in its stored spelling.</summary>
    [Fact]
    public void Listed_IsLinuxOnly()
    {
        ServerModules.Linux.Should().Be("Linux");
        ServerModules.Listed.Should().Equal("Linux");
    }

    /// <summary>The development and demo stand-in is spelled as stored and never offered in the catalog.</summary>
    [Fact]
    public void Sandbox_IsNeverListed()
    {
        ServerModules.Sandbox.Should().Be("Sandbox");
        ServerModules.Listed.Should().NotContain(ServerModules.Sandbox);
    }

    /// <summary>Ids match ignoring case, so a row stored as <c>HestiaCP</c> and a plugin that declares <c>hestiacp</c> are one module.</summary>
    /// <param name="a">The first id.</param>
    /// <param name="b">The second id.</param>
    [Theory]
    [InlineData("HestiaCP", "hestiacp")]
    [InlineData("PANEL", "panel")]
    [InlineData("hestiacp", "hestiacp")]
    public void Same_IgnoresCase(string a, string b)
    {
        ServerModules.Same(a, b).Should().BeTrue();
    }

    /// <summary>Different ids, and a missing id on either side, are never the same module.</summary>
    /// <param name="a">The first id, or null.</param>
    /// <param name="b">The second id, or null.</param>
    [Theory]
    [InlineData("HestiaCP", "panel")]
    [InlineData("HestiaCP", "HestiaCP ")]
    [InlineData(null, "hestiacp")]
    [InlineData("hestiacp", null)]
    [InlineData(null, null)]
    public void Same_DifferentOrMissingIds_AreNotTheSame(string? a, string? b)
    {
        ServerModules.Same(a, b).Should().BeFalse();
    }
}
