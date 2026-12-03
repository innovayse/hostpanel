namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>An order the certificate gateway cancels or revokes: the service it belongs to, the authority's reference and why.</summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="ProvisioningRef">The authority's reference.</param>
/// <param name="Reason">The host's reason.</param>
public sealed record CertificateActionInstruction(int ServiceId, string ProvisioningRef, string Reason);
