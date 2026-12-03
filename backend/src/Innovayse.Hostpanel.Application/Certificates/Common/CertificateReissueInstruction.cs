using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>A reissue instruction for the certificate gateway. The CSR and the approver address are never logged, so the printed form leaves them out.</summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="ProvisioningRef">The authority's reference of the order.</param>
/// <param name="CsrPem">The new CSR in PEM form.</param>
/// <param name="CommonName">The common name, lower case.</param>
/// <param name="Sans">The names besides the common name.</param>
/// <param name="DcvMethod">The validation method.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation.</param>
/// <param name="ApproverEmails">The approver address per name (the common name or a SAN) for e-mail validation; a name it does not list uses <paramref name="ApproverEmail"/>.</param>
public sealed record CertificateReissueInstruction(
    int ServiceId,
    string ProvisioningRef,
    string CsrPem,
    string CommonName,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    IReadOnlyDictionary<string, string>? ApproverEmails = null)
{
    /// <summary>Prints the instruction without the CSR and the approver.</summary>
    /// <returns>The printed form.</returns>
    public override string ToString() => $"{nameof(CertificateReissueInstruction)} {{ {nameof(ServiceId)} = {ServiceId} }}";
}
