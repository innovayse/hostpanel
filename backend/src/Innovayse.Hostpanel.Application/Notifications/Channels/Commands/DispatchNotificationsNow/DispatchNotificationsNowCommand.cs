using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsNow;

/// <summary>
/// Starts one extra notification dispatch pass right after rows were written, so a message does not wait for the
/// scheduled pass. A different command from the scheduled chain's, so it never starts a second chain.
/// </summary>
public sealed record DispatchNotificationsNowCommand : IRecurringJob;
