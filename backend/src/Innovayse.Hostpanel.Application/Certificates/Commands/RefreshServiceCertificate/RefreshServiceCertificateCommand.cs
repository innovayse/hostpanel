namespace Innovayse.Hostpanel.Application.Certificates.Commands.RefreshServiceCertificate;

/// <summary>Command for staff to bring the certificate of a service up to date now instead of at its next scheduled check.</summary>
/// <param name="ServiceId">Primary key of the service.</param>
public sealed record RefreshServiceCertificateCommand(int ServiceId);
