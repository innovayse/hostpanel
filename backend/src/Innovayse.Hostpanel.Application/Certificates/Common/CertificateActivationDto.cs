namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>Where a certificate service is activated: the authority account its certificate is ordered on, and the host's own key of the certificate.</summary>
/// <param name="ServerId">The authority account.</param>
/// <param name="ServiceReference">The host's reference of the certificate, recorded as the service's reference.</param>
public sealed record CertificateActivationDto(int ServerId, string ServiceReference);
