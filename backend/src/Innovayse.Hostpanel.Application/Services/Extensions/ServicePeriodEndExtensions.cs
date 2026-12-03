using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Services.Extensions;

/// <summary>
/// Answers whether a service is to end at the end of its period, the one rule the trial use cases share: such a
/// trial is never converted, it is terminated. Billing reads the same rule from
/// <see cref="EndsAtPeriodEnd(RenewableServiceDto)"/>.
/// </summary>
public static class ServicePeriodEndExtensions
{
    /// <summary>
    /// Whether the service is to end at the end of its period: the automation terminates it at the end of the cycle,
    /// or an open cancellation request covers it.
    /// </summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the service is set to terminate at the end of its cycle or a cancellation request is open.</returns>
    public static async Task<bool> EndsAtPeriodEndAsync(this IHostpanelDbContext context, ClientService service, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(service);

        var hasOpenCancellation = !service.AutoTerminateEndOfCycle
            && await context.CancellationRequests.AsNoTracking()
                .AnyAsync(r => r.ServiceId == service.Id && r.Status == CancellationStatus.Open, ct);

        return EndsAtPeriodEnd(service.AutoTerminateEndOfCycle, hasOpenCancellation);
    }

    /// <summary>Whether a renewable service ends at the end of its paid period instead of renewing.</summary>
    /// <param name="service">The service as Billing reads it.</param>
    /// <returns><see langword="true"/> when no further period is to be billed.</returns>
    public static bool EndsAtPeriodEnd(this RenewableServiceDto service)
    {
        ArgumentNullException.ThrowIfNull(service);

        return EndsAtPeriodEnd(service.AutoTerminateEndOfCycle, service.HasOpenCancellation);
    }

    /// <summary>The rule itself: set to terminate at the end of the cycle, or asked to be cancelled.</summary>
    /// <param name="autoTerminateEndOfCycle">The service is set to terminate at the end of its cycle.</param>
    /// <param name="hasOpenCancellation">The service has an open cancellation request.</param>
    /// <returns><see langword="true"/> when either holds.</returns>
    private static bool EndsAtPeriodEnd(bool autoTerminateEndOfCycle, bool hasOpenCancellation) =>
        autoTerminateEndOfCycle || hasOpenCancellation;
}
