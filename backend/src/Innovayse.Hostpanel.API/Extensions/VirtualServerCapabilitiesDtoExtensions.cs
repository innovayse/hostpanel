using Innovayse.Hostpanel.API.Responses;
using Innovayse.Hostpanel.Application.Provisioning.Common;

namespace Innovayse.Hostpanel.API.Extensions;

/// <summary>Maps <see cref="VirtualServerCapabilitiesDto"/> to its wire shape.</summary>
public static class VirtualServerCapabilitiesDtoExtensions
{
    /// <summary>Maps the capabilities to the response the portal reads.</summary>
    /// <param name="capabilities">The capabilities the use case answered.</param>
    /// <returns>The response, with each action named as <see cref="VirtualServerActionExtensions.ToWire"/> names it.</returns>
    public static VirtualServerCapabilitiesResponse ToResponse(this VirtualServerCapabilitiesDto capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);

        return new VirtualServerCapabilitiesResponse(
            capabilities.IsVirtualServer, capabilities.Actions.Select(action => action.ToWire()).ToList(), capabilities.SshKeyOnly);
    }
}
