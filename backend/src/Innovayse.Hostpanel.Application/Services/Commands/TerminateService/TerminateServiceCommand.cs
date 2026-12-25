using Innovayse.Hostpanel.Application.Services.Commands.TerminateService.Enums;

namespace Innovayse.Hostpanel.Application.Services.Commands.TerminateService;

/// <summary>
/// Permanently terminates a client service: its hosting account is removed from the panel first, then
/// the service is marked terminated on the platform.
/// </summary>
/// <param name="ServiceId">The service primary key; the route id wins over any id in the body.</param>
/// <param name="Reason">Human-readable reason, passed on to the panel; or <see langword="null"/> when the caller gives none.</param>
/// <param name="Source">
/// Why, for the activity log. When <see langword="null"/> the handler infers it: a running trial is <see cref="TerminationSource.Trial"/>,
/// a service suspended for an overdue invoice is <see cref="TerminationSource.Overdue"/>, anything else <see cref="TerminationSource.Manual"/>.
/// </param>
public sealed record TerminateServiceCommand(int ServiceId, string? Reason = null, TerminationSource? Source = null);
