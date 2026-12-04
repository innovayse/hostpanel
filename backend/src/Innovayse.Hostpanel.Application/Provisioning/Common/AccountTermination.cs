namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>What a provider answers for a terminate it accepted: the account is gone now, or the platform removes it later.</summary>
/// <param name="RemovalScheduledAt">
/// When the platform removes the server and its disk, or <see langword="null"/> when it was removed already. The service is
/// terminated for billing either way; the date only tells staff when the platform deletes the data.
/// </param>
public sealed record AccountTermination(DateTimeOffset? RemovalScheduledAt)
{
    /// <summary>Gets the answer for an account that is gone now.</summary>
    public static AccountTermination Removed { get; } = new((DateTimeOffset?)null);
}
