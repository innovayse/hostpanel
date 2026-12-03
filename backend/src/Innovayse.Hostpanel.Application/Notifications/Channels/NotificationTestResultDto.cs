namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>What became of a test message.</summary>
/// <param name="Outcome">
/// <c>Delivered</c>, <c>RetryLater</c>, <c>Failed</c> or <c>Skipped</c> as the channel answered, or <c>Unavailable</c> when
/// the plugin is switched off, misconfigured, threw or did not answer in time.
/// </param>
/// <param name="Reason">The channel's short reason code, or a host code, or <see langword="null"/>.</param>
public sealed record NotificationTestResultDto(string Outcome, string? Reason);
