namespace Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

/// <summary>How a virtual server of a platform and the services of the host stand to each other.</summary>
public enum VirtualServerLinkState
{
    /// <summary>The platform holds the server and a live service of the host points at it.</summary>
    Linked = 1,

    /// <summary>The platform holds the server and no live service of the host points at it.</summary>
    Unlinked = 2,

    /// <summary>A live service of the host points at a server the platform does not hold.</summary>
    ServiceMissing = 3,
}
