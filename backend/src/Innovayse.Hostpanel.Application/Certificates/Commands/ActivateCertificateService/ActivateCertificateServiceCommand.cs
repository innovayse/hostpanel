namespace Innovayse.Hostpanel.Application.Certificates.Commands.ActivateCertificateService;

/// <summary>
/// Activates a pending certificate service: takes the authority account the product names (or, for a product saved before it
/// could name one, picks one from the product's server group), records the certificate
/// awaiting the client's CSR, and answers the account and reference the service is activated with. Nothing is bought here; the
/// order is placed when the client submits. Sent by the provisioning of a service whose product is a certificate, which activates
/// the service itself.
/// </summary>
/// <param name="ServiceId">The pending service.</param>
/// <param name="ProductCode">The authority's product id the product names as its package.</param>
/// <param name="ServerGroupId">The product's server group, or <see langword="null"/> when it names none.</param>
/// <param name="CertificateServerId">The authority account the operator chose for the product, or <see langword="null"/> when none is chosen.</param>
public sealed record ActivateCertificateServiceCommand(int ServiceId, string? ProductCode, int? ServerGroupId, int? CertificateServerId = null);
