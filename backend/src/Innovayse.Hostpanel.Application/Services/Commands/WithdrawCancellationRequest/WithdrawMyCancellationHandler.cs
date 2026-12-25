using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;

/// <summary>
/// Withdraws the open end-of-period cancellation request of one of the calling client's own services, refusing every
/// service that is not theirs. Ownership is settled first, then the shared <see cref="WithdrawCancellationRequestCommand"/> acts.
/// </summary>
public sealed class WithdrawMyCancellationHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Wolverine bus, used to reach the shared use case once ownership is settled.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes the handler.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Wolverine bus, used to reach the shared use case once ownership is settled.</param>
    public WithdrawMyCancellationHandler(IServiceOwnership ownership, IHostpanelDbContext context, IMessageBus bus)
    {
        _ownership = ownership;
        _context = context;
        _bus = bus;
    }

    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, <c>SERVICE_NOT_FOUND</c> when the service is not the caller's or does not exist, or
    /// <c>CANCELLATION_REQUEST_NOT_FOUND</c> when the service has no open end-of-period request.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result> HandleAsync(WithdrawMyCancellationCommand cmd, CancellationToken ct)
    {
        var ownershipOutcome = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownershipOutcome.IsFailure)
        {
            return ownershipOutcome;
        }

        var requestId = await _context.CancellationRequests
            .AsNoTracking()
            .Where(r => r.ServiceId == cmd.ServiceId
                && r.Status == CancellationStatus.Open
                && r.Type == CancellationType.EndOfBillingPeriod)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(ct);
        if (requestId is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CANCELLATION_REQUEST_NOT_FOUND);
        }

        return await _bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId.Value), ct);
    }
}
