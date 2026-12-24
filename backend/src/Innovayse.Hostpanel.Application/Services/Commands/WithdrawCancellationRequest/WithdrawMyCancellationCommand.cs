using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;

/// <summary>Withdraws the open end-of-period cancellation request of one of the caller's own services.</summary>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
public sealed record WithdrawMyCancellationCommand(int ServiceId) : ICallerScopedServiceMessage;
