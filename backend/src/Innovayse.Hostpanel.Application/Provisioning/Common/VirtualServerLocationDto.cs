namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>A location a virtual server can be created in, as the platform lists it for the admin who builds a product.</summary>
/// <param name="Id">The location id exactly as the platform knows it; the host sends it back when it creates a server there.</param>
/// <param name="Name">The display name the platform gives the location.</param>
/// <param name="CountryCode">The ISO 3166-1 alpha-2 country code, or <see langword="null"/> when the platform does not say.</param>
/// <param name="City">The city, or <see langword="null"/> when the platform does not say.</param>
/// <param name="AvailablePlans">The names of the plans that can be created there, or <see langword="null"/> when the platform does not say, which means every plan.</param>
public sealed record VirtualServerLocationDto(
    string Id, string Name, string? CountryCode, string? City, IReadOnlyList<string>? AvailablePlans);
