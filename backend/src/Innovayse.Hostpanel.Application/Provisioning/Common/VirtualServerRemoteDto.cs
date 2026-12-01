using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>A virtual server the platform holds, as it lists it.</summary>
/// <param name="ProvisioningRef">The platform's reference for the server, in the form a create answered, so it can be matched to a service.</param>
/// <param name="Name">The server's name, or <see langword="null"/> when the platform does not say.</param>
/// <param name="Status">Whether the server is active or suspended.</param>
/// <param name="Plan">The plan the server is on, or <see langword="null"/> when the platform does not say.</param>
public sealed record VirtualServerRemoteDto(string ProvisioningRef, string? Name, HostedAccountStatus Status, string? Plan);
