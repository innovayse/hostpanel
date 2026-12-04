namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>An issued certificate: public material only, never a private key.</summary>
/// <param name="CertificatePem">The leaf certificate in PEM form.</param>
/// <param name="ChainPem">The intermediate certificates in PEM form, possibly empty.</param>
/// <param name="SerialNumber">The serial number.</param>
/// <param name="NotBefore">The start of validity.</param>
/// <param name="NotAfter">The end of validity.</param>
public sealed record IssuedCertificateDto(string CertificatePem, string ChainPem, string SerialNumber, DateTimeOffset NotBefore, DateTimeOffset NotAfter);
