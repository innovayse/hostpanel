using Innovayse.Hostpanel.API.Extensions;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>The wire names of the virtual server actions: the portal's <c>VirtualServerAction</c> values, and one for every action the host has.</summary>
public sealed class VirtualServerActionExtensionsTests
{
    /// <summary>Each action has the route segment the portal calls it by.</summary>
    /// <param name="action">The action.</param>
    /// <param name="wire">The name the portal uses.</param>
    [Theory]
    [InlineData(VirtualServerAction.Start, "start")]
    [InlineData(VirtualServerAction.Stop, "stop")]
    [InlineData(VirtualServerAction.Reboot, "reboot")]
    [InlineData(VirtualServerAction.ForcePowerOff, "force-power-off")]
    [InlineData(VirtualServerAction.Rebuild, "rebuild")]
    [InlineData(VirtualServerAction.ResetRootPassword, "root-password")]
    [InlineData(VirtualServerAction.Console, "console")]
    [InlineData(VirtualServerAction.Usage, "usage")]
    public void ToWire_NamesTheActionAsThePortalDoes(VirtualServerAction action, string wire)
    {
        action.ToWire().Should().Be(wire);
    }

    /// <summary>No action is left without a name, and no two share one.</summary>
    [Fact]
    public void ToWire_NamesEveryActionOnce()
    {
        var names = Enum.GetValues<VirtualServerAction>().Select(action => action.ToWire()).ToList();

        names.Should().OnlyHaveUniqueItems().And.HaveCount(8);
    }

    /// <summary>A value the API does not know is refused rather than named.</summary>
    [Fact]
    public void ToWire_AnUnknownAction_Throws()
    {
        var act = () => ((VirtualServerAction)99).ToWire();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>The capabilities response carries the flag and the wire names, in order.</summary>
    [Fact]
    public void ToResponse_CarriesTheFlagAndTheWireNames()
    {
        var response = new VirtualServerCapabilitiesDto(true, [VirtualServerAction.Reboot, VirtualServerAction.ResetRootPassword]).ToResponse();

        response.IsVirtualServer.Should().BeTrue();
        response.Actions.Should().Equal("reboot", "root-password");
        VirtualServerCapabilitiesDto.None.ToResponse().Actions.Should().BeEmpty();
        VirtualServerCapabilitiesDto.None.ToResponse().IsVirtualServer.Should().BeFalse();
    }
}
