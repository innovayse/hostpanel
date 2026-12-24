using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.DeleteCancellationRequest;

/// <summary>
/// Removes a cancellation request from staff's list. An open request is withdrawn through
/// <see cref="WithdrawCancellationRequestCommand"/>, so a termination the request switched on is switched off with it;
/// a request that is no longer open is only history and its row is deleted.
/// </summary>
public sealed class DeleteCancellationRequestHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Wolverine bus, used to withdraw an open request through the one withdraw use case.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Wolverine bus, used to withdraw an open request through the one withdraw use case.</param>
    public DeleteCancellationRequestHandler(IHostpanelDbContext context, IMessageBus bus)
    {
        _context = context;
        _bus = bus;
    }

    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="cmd">The cancellation request to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>CANCELLATION_REQUEST_NOT_FOUND</c> when the id names no request.</returns>
    public async Task<Result> HandleAsync(DeleteCancellationRequestCommand cmd, CancellationToken ct)
    {
        var request = await _context.CancellationRequests.FirstOrDefaultAsync(r => r.Id == cmd.Id, ct);
        if (request is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CANCELLATION_REQUEST_NOT_FOUND);
        }

        if (request.Status == CancellationStatus.Open)
        {
            return await _bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(request.Id), ct);
        }

        _context.CancellationRequests.Remove(request);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
