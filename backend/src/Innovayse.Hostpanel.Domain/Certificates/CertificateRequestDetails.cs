using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Domain.Certificates;

/// <summary>
/// A certificate request the host checked: the CSR, its names and how they are validated. Kept on a certificate while the
/// reissue it was sent with is unresolved, so the request the authority works on is the one the host records once the reissue
/// resolves. The CSR and the approver addresses are personal data and are never logged.
/// </summary>
/// <param name="CsrPem">The CSR.</param>
/// <param name="CommonName">The common name of the CSR, lower case.</param>
/// <param name="Sans">The names besides the common name, lower case, each once.</param>
/// <param name="DcvMethod">The validation method.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation, otherwise <see langword="null"/>.</param>
/// <param name="ApproverEmails">The approver address per name for e-mail validation, or <see langword="null"/> when every name uses <paramref name="ApproverEmail"/>.</param>
public sealed record CertificateRequestDetails(
    string CsrPem,
    string CommonName,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    IReadOnlyDictionary<string, string>? ApproverEmails);
