using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>One line of the comparison of a platform's servers with the host's services.</summary>
/// <param name="State">How the server and the service stand to each other.</param>
/// <param name="ProvisioningRef">The reference the platform lists the server under, which the service stores.</param>
/// <param name="Name">The server's name on the platform, or <see langword="null"/> when the platform does not say or does not hold it.</param>
/// <param name="Status">The server's status on the platform, or <see langword="null"/> when the platform does not hold it.</param>
/// <param name="Plan">The server's plan on the platform, or <see langword="null"/> when the platform does not say or does not hold it.</param>
/// <param name="ServiceId">The service that points at the server, or <see langword="null"/> when none does.</param>
public sealed record VirtualServerReconciliationRowDto(
    VirtualServerLinkState State,
    string ProvisioningRef,
    string? Name,
    HostedAccountStatus? Status,
    string? Plan,
    int? ServiceId);
