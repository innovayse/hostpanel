namespace Innovayse.Hostpanel.Application.Certificates.Commands.RenewServiceCertificate;

/// <summary>
/// Command for staff to renew the certificate of a service: a new order at the authority, linked to the current one, with the
/// current request. Staff send it once the renewal is paid; the certificate already issued stays downloadable until the new one is.
/// </summary>
/// <param name="ServiceId">Primary key of the service.</param>
public sealed record RenewServiceCertificateCommand(int ServiceId);
