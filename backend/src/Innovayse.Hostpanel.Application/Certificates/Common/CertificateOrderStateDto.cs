using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>An order at the certificate authority and where it stands, as the gateway answers it.</summary>
/// <param name="ProvisioningRef">The authority's reference of the order.</param>
/// <param name="Status">Where it stands; never <see cref="CertificateOrderStatus.AwaitingConfiguration"/> or <see cref="CertificateOrderStatus.Submitting"/>.</param>
/// <param name="ValidationSteps">The validation steps.</param>
/// <param name="NotAfter">The end of validity of the issued certificate when the authority reports it.</param>
public sealed record CertificateOrderStateDto(
    string ProvisioningRef,
    CertificateOrderStatus Status,
    IReadOnlyList<CertificateValidationStep> ValidationSteps,
    DateTimeOffset? NotAfter);
