namespace Innovayse.Hostpanel.Application.Certificates.Commands.CancelServiceCertificate;

/// <summary>Command for staff to cancel the certificate order of a service before it is issued.</summary>
/// <param name="ServiceId">Primary key of the service.</param>
public sealed record CancelServiceCertificateCommand(int ServiceId);
