using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.ReissueMyCertificate;

/// <summary>
/// Command for a signed-in client to reissue the issued certificate of one of their services with a new CSR, for example after
/// a lost or exposed key. The CSR and the approver are never logged, so the printed form leaves them out.
/// </summary>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
/// <param name="CsrPem">The new CSR in PEM form. Never a private key.</param>
/// <param name="Sans">The names besides the common name; they must be exactly the CSR's.</param>
/// <param name="DcvMethod">How control of the names is proven.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation.</param>
/// <param name="ApproverEmails">The approver address per name (the common name or a SAN) for e-mail validation; a name it does not list uses <paramref name="ApproverEmail"/>.</param>
public sealed record ReissueMyCertificateCommand(
    int ServiceId,
    string CsrPem,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    IReadOnlyDictionary<string, string>? ApproverEmails = null) : ICallerScopedServiceMessage
{
    /// <summary>Prints the command without the CSR and the approver.</summary>
    /// <returns>The printed form.</returns>
    public override string ToString() => $"{nameof(ReissueMyCertificateCommand)} {{ {nameof(ServiceId)} = {ServiceId}, {nameof(DcvMethod)} = {DcvMethod} }}";
}
