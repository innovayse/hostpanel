using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.SubmitMyCertificate;

/// <summary>
/// Command for a signed-in client to configure the certificate of one of their services: the CSR, the names, the validation
/// method and, for an organization or extended validation product, the organization. It orders the certificate. The CSR, the
/// approver and the organization are never logged, so the printed form leaves them out.
/// </summary>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
/// <param name="CsrPem">The CSR in PEM form. Never a private key.</param>
/// <param name="Sans">The names besides the common name; they must be exactly the CSR's.</param>
/// <param name="DcvMethod">How control of the names is proven.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation.</param>
/// <param name="Organization">The organization for an organization or extended validation product.</param>
/// <param name="ApproverEmails">The approver address per name (the common name or a SAN) for e-mail validation; a name it does not list uses <paramref name="ApproverEmail"/>.</param>
public sealed record SubmitMyCertificateCommand(
    int ServiceId,
    string CsrPem,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    CertificateOrganization? Organization,
    IReadOnlyDictionary<string, string>? ApproverEmails = null) : ICallerScopedServiceMessage
{
    /// <summary>Prints the command without the CSR, the approver and the organization.</summary>
    /// <returns>The printed form.</returns>
    public override string ToString() => $"{nameof(SubmitMyCertificateCommand)} {{ {nameof(ServiceId)} = {ServiceId}, {nameof(DcvMethod)} = {DcvMethod} }}";
}
