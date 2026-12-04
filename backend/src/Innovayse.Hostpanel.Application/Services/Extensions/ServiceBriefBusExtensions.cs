using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Application.Services.Queries.GetServiceBrief;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Extensions;

/// <summary>
/// The shape other modules ask the Services module for the owner, status and billing cycle of a service, so none of them reads
/// the services tables.
/// </summary>
public static class ServiceBriefBusExtensions
{
    /// <summary>Reads the brief of a service.</summary>
    /// <param name="bus">The Wolverine bus to dispatch the query through.</param>
    /// <param name="serviceId">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The brief, or <see langword="null"/> when the id names no service.</returns>
    public static async Task<ServiceBriefDto?> FindServiceBriefAsync(this IMessageBus bus, int serviceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);

        var result = await bus.InvokeAsync<Result<ServiceBriefDto>>(new GetServiceBriefQuery(serviceId), ct);

        return result.Value;
    }
}
