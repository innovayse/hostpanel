using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>The names and validation of a certificate the host checked.</summary>
/// <param name="CommonName">The common name, lower case.</param>
/// <param name="Sans">The names besides the common name, lower case, each once.</param>
/// <param name="DcvMethod">The validation method.</param>
/// <param name="ApproverEmail">The approver address, lower case, for e-mail validation.</param>
/// <param name="Organization">The organization, for an organization or extended validation product.</param>
/// <param name="ApproverEmails">The approver address per name, lower case, for e-mail validation, or <see langword="null"/> when every name uses <paramref name="ApproverEmail"/>.</param>
public sealed record CheckedCertificateSpec(
    string CommonName,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    CertificateOrganization? Organization,
    IReadOnlyDictionary<string, string>? ApproverEmails = null)
{
    /// <summary>Prints the names only, never the approver or the organization.</summary>
    /// <returns>The printed form.</returns>
    public override string ToString() => $"{nameof(CheckedCertificateSpec)} {{ {nameof(CommonName)} = {CommonName}, {nameof(DcvMethod)} = {DcvMethod} }}";
}
