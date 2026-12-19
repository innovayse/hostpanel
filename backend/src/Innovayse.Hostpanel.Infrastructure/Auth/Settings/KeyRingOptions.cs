namespace Innovayse.Hostpanel.Infrastructure.Auth.Settings;

/// <summary>
/// How the Data Protection key ring is encrypted at rest. Bound from the <c>DataProtection</c> section
/// (<c>DataProtection__Certificate</c> and <c>DataProtection__CertificatePassword</c> in compose). The ring itself
/// always lives in the database; these settings only decide whether each key's XML is encrypted with a certificate
/// before it is stored there.
/// </summary>
public sealed class KeyRingOptions
{
    /// <summary>The configuration section these options bind from.</summary>
    public const string SectionName = "DataProtection";

    /// <summary>
    /// The certificate that encrypts the keys, a PKCS#12 archive in base64 holding its private key; empty leaves the
    /// keys unencrypted, guarded only by the database's access control. Keep the same certificate across deploys: a
    /// key encrypted with a certificate that is gone can no longer be read.
    /// </summary>
    public string Certificate { get; init; } = string.Empty;

    /// <summary>The password of the PKCS#12 archive in <see cref="Certificate"/>; empty for an archive without one.</summary>
    public string CertificatePassword { get; init; } = string.Empty;
}
