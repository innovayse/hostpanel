using System.ComponentModel.DataAnnotations;

namespace Innovayse.Hostpanel.Shared.Settings;

/// <summary>
/// How the host handles the certificates it sells through certificate plugins. Bound from the <c>Certificates</c> section;
/// every value has a safe default.
/// </summary>
public sealed class CertificateOptions
{
    /// <summary>The configuration section these options bind from.</summary>
    public const string SectionName = "Certificates";

    /// <summary>
    /// Whether terminating a certificate service also revokes its issued certificate. Off by default: a revocation cannot be
    /// undone and the authority often refunds nothing, so an order that is not issued yet is always cancelled and an issued
    /// certificate is revoked only when the operator turns this on. The default of the admin setting
    /// <c>certificates.revoke_on_termination</c>: a stored <c>true</c> or <c>false</c> there wins, an empty one follows this.
    /// </summary>
    public bool RevokeOnTermination { get; init; }

    /// <summary>Minutes between two questions about one order the authority still works on.</summary>
    [Range(1, 1440)]
    public int RecheckAfterMinutes { get; init; } = 10;

    /// <summary>Gets <see cref="RecheckAfterMinutes"/> as a span.</summary>
    public TimeSpan RecheckAfter => TimeSpan.FromMinutes(RecheckAfterMinutes);
}
