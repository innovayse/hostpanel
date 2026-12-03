using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderLocation;

/// <summary>Resolves the location a virtual server of a product is placed in, from what the client or staff chose.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="LocationId">The location chosen, or <see langword="null"/> for none.</param>
/// <param name="Mode">Whether a client orders a new server or staff import an existing one; see <see cref="LocationResolutionMode"/>.</param>
public sealed record ResolveOrderLocationQuery(
    int ProductId, string? LocationId, LocationResolutionMode Mode = LocationResolutionMode.ClientOrder);
