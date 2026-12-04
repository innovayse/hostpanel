namespace Innovayse.Hostpanel.Application.Certificates.Commands.RevokeServiceCertificate;

/// <summary>
/// Command for staff to revoke the issued certificate of a service. A revocation cannot be undone and is often not refunded, so
/// the request must say so explicitly.
/// </summary>
/// <param name="ServiceId">Primary key of the service.</param>
/// <param name="Confirm">Must be <see langword="true"/>: the caller confirms the revocation is irreversible.</param>
public sealed record RevokeServiceCertificateCommand(int ServiceId, bool Confirm);
