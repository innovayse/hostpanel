using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Domain.Certificates;

/// <summary>
/// One validation step of a certificate order as the authority last reported it: the proof it wants for one name, or an
/// organization check. The instructions are published in DNS or on the web anyway, so they are shown to the client.
/// </summary>
/// <param name="Name">The name the step proves control of, or <see langword="null"/> for an organization step.</param>
/// <param name="Method">The method of a domain step, or <see langword="null"/> for an organization step.</param>
/// <param name="Status">Where the step stands.</param>
/// <param name="ApproverEmail">The address the approval e-mail went to, for an e-mail step.</param>
/// <param name="HttpUrl">The URL the file must be served at, for an HTTP step.</param>
/// <param name="HttpContent">The content the file must have, for an HTTP step.</param>
/// <param name="CnameHost">The host name of the CNAME record, for a CNAME step.</param>
/// <param name="CnameTarget">The target of the CNAME record, for a CNAME step.</param>
/// <param name="TxtRecordName">The fully qualified name of the TXT record, for a DNS TXT step.</param>
/// <param name="TxtRecordValue">The value the TXT record must hold, for a DNS TXT step.</param>
public sealed record CertificateValidationStep(
    string? Name,
    CertificateDcvMethod? Method,
    CertificateValidationStepStatus Status,
    string? ApproverEmail,
    string? HttpUrl,
    string? HttpContent,
    string? CnameHost,
    string? CnameTarget,
    string? TxtRecordName = null,
    string? TxtRecordValue = null);
