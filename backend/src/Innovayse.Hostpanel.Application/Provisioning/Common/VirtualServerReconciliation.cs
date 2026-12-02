using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The one comparison of the servers a platform holds against the services of the host that stand on it. Pure: it reads the two sides
/// and says how they stand; it neither calls the platform nor changes a service, so reconciling is never an automatic write.
/// </summary>
public static class VirtualServerReconciliation
{
    /// <summary>Compares what the platform lists with the services that hold a server on it.</summary>
    /// <param name="remote">What the platform lists.</param>
    /// <param name="services">The services of the platform's server that hold a server (<see cref="ClientService.HoldsHostingAccount"/>).</param>
    /// <returns>
    /// A line for each server the platform lists, <see cref="VirtualServerLinkState.Linked"/> when a service points at it and
    /// <see cref="VirtualServerLinkState.Unlinked"/> when none does, in the platform's order, then a
    /// <see cref="VirtualServerLinkState.ServiceMissing"/> line for each service whose server the platform does not list, by service id.
    /// </returns>
    public static IReadOnlyList<VirtualServerReconciliationRowDto> Between(
        IReadOnlyList<VirtualServerRemoteDto> remote, IReadOnlyList<ClientService> services)
    {
        ArgumentNullException.ThrowIfNull(remote);
        ArgumentNullException.ThrowIfNull(services);

        var servicesByRef = services
            .Where(service => service.ProvisioningRef is not null)
            .GroupBy(service => service.ProvisioningRef!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(service => service.Id).First(), StringComparer.Ordinal);

        List<VirtualServerReconciliationRowDto> rows = [];
        foreach (var server in remote)
        {
            servicesByRef.TryGetValue(server.ProvisioningRef, out var service);
            rows.Add(new VirtualServerReconciliationRowDto(
                service is null ? VirtualServerLinkState.Unlinked : VirtualServerLinkState.Linked,
                server.ProvisioningRef, server.Name, server.Status, server.Plan, service?.Id));
        }

        var listed = remote.Select(server => server.ProvisioningRef).ToHashSet(StringComparer.Ordinal);
        rows.AddRange(servicesByRef.Values
            .Where(service => !listed.Contains(service.ProvisioningRef!))
            .OrderBy(service => service.Id)
            .Select(service => new VirtualServerReconciliationRowDto(
                VirtualServerLinkState.ServiceMissing, service.ProvisioningRef!, null, null, null, service.Id)));
        return rows;
    }
}
