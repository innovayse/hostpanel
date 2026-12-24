using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;

/// <summary>
/// Withdraws an open cancellation request. When the request itself had switched the service's end-of-cycle termination on,
/// the termination and its reason are switched off again; when staff had set it, it stays as staff left it. The request row
/// is kept with the status <see cref="CancellationStatus.Withdrawn"/>.
/// </summary>
public sealed class WithdrawCancellationRequestHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Stages the activity log line in the same save as the withdrawal.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Stages the activity log line in the same save as the withdrawal.</param>
    public WithdrawCancellationRequestHandler(IHostpanelDbContext context, IActivityLogger activity)
    {
        _context = context;
        _activity = activity;
    }

    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="cmd">The request to withdraw.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>CANCELLATION_REQUEST_NOT_FOUND</c> when the id names no request or the request is no longer open.</returns>
    public async Task<Result> HandleAsync(WithdrawCancellationRequestCommand cmd, CancellationToken ct)
    {
        // Tracked, not AsNoTracking: the request and the service are changed below and saved in this same pass.
        var request = await _context.CancellationRequests.FirstOrDefaultAsync(r => r.Id == cmd.RequestId, ct);
        if (request is null || request.Status != CancellationStatus.Open)
        {
            return Result.FailureCode(HostpanelErrorCodes.CANCELLATION_REQUEST_NOT_FOUND);
        }

        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == request.ServiceId, ct);
        if (service is not null && request.SetAutoTerminate && service.AutoTerminateEndOfCycle)
        {
            // Only what the request itself switched on is switched off; the other automation settings stay.
            service.ConfigureAutomation(
                service.AutoRenew, service.OverrideAutoSuspend, service.SuspendUntil, autoTerminateEndOfCycle: false, autoTerminateReason: null);
        }

        request.Withdraw();
        await _activity.RecordAsync(
            new ActivityLogEntry(
                service?.ClientId,
                $"Withdrew cancellation request #{request.Id} of service #{request.ServiceId}"),
            ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
