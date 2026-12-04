using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>What a termination of a hosting account or a virtual server came to.</summary>
/// <param name="Outcome">Whether the provider was told, had nothing to tell, or refused.</param>
/// <param name="RemovalScheduledAt">
/// When the platform removes a virtual server it terminated but keeps until then, or <see langword="null"/> when the account is
/// gone, there was nothing to remove or the termination failed.
/// </param>
public sealed record HostedAccountTerminationResult(HostedAccountOutcome Outcome, DateTimeOffset? RemovalScheduledAt = null);
