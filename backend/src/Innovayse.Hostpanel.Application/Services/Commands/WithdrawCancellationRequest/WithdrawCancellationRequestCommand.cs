namespace Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;

/// <summary>
/// Withdraws an open cancellation request: the service is no longer to end because of it. Who withdrew it is taken
/// from the current caller by the activity log, so the command names no actor.
/// </summary>
/// <param name="RequestId">The cancellation request primary key.</param>
public sealed record WithdrawCancellationRequestCommand(int RequestId);
