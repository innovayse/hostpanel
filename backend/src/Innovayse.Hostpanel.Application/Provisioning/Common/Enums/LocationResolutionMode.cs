namespace Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

/// <summary>Who a virtual server's location is being resolved for, which decides the checks <see cref="ProductLocationCatalog"/> runs.</summary>
public enum LocationResolutionMode
{
    /// <summary>
    /// A client ordering a new server: the product must be on sale, and a chosen location must still be offered by the platform.
    /// </summary>
    ClientOrder = 0,

    /// <summary>
    /// Staff recording a server that already exists on the platform: the product may be retired and the platform is not asked, but
    /// the location must still be one the product allows.
    /// </summary>
    StaffImport = 1,
}
