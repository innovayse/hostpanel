using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// Reads a certificate signing request the way a certificate authority will, before anything is ordered: one PEM block whose
/// signature verifies, a common name, and a key of an accepted algorithm and size. Pure and free of I/O. Neither the CSR nor any
/// part of it is logged; a text that holds a private key is refused with its own code and never kept.
/// </summary>
public static class CsrInspector
{
    /// <summary>The smallest RSA key an authority accepts, in bits.</summary>
    public const int MinRsaKeySize = 2048;

    /// <summary>The smallest elliptic curve key an authority accepts, in bits (P-256).</summary>
    public const int MinEcKeySize = 256;

    /// <summary>The PEM label of a CSR.</summary>
    private const string CsrLabel = "CERTIFICATE REQUEST";

    /// <summary>The old PEM label some tools still write.</summary>
    private const string LegacyCsrLabel = "NEW CERTIFICATE REQUEST";

    /// <summary>The object identifier of the common name attribute.</summary>
    private const string CommonNameOid = "2.5.4.3";

    /// <summary>The object identifier of the subject alternative name extension.</summary>
    private const string SubjectAlternativeNameOid = "2.5.29.17";

    /// <summary>The object identifier of RSASSA-PSS, whose digest is named in its parameters.</summary>
    private const string RsaPssOid = "1.2.840.113549.1.1.10";

    /// <summary>The signature algorithms whose digest is SHA-256 or stronger: RSA PKCS#1 v1.5 and ECDSA with SHA-256, 384 and 512.</summary>
    private static readonly HashSet<string> StrongSignatureOids = new(StringComparer.Ordinal)
    {
        "1.2.840.113549.1.1.11",
        "1.2.840.113549.1.1.12",
        "1.2.840.113549.1.1.13",
        "1.2.840.10045.4.3.2",
        "1.2.840.10045.4.3.3",
        "1.2.840.10045.4.3.4",
    };

    /// <summary>The digests an RSASSA-PSS signature may use: SHA-256, 384 and 512.</summary>
    private static readonly HashSet<string> StrongDigestOids = new(StringComparer.Ordinal)
    {
        "2.16.840.1.101.3.4.2.1",
        "2.16.840.1.101.3.4.2.2",
        "2.16.840.1.101.3.4.2.3",
    };

    /// <summary>Reads and checks a CSR.</summary>
    /// <param name="pem">The CSR in PEM form, as the client pasted it.</param>
    /// <returns>
    /// What the CSR asks for, or <c>CERTIFICATE_PRIVATE_KEY_REFUSED</c> when the text holds a private key,
    /// <c>CERTIFICATE_CSR_INVALID</c> when it is not exactly one CSR whose signature verifies and that has a common name, or
    /// <c>CERTIFICATE_CSR_KEY_WEAK</c> when its key is not RSA of at least 2048 bits or an elliptic curve key of at least 256, or
    /// <c>CERTIFICATE_CSR_SIGNATURE_WEAK</c> when it is signed with SHA-1 or a weaker digest.
    /// </returns>
    public static Result<CsrInfo> Inspect(string? pem)
    {
        if (string.IsNullOrWhiteSpace(pem))
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
        }

        // A key pasted by mistake is refused before anything parses or keeps the text.
        if (pem.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase))
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_PRIVATE_KEY_REFUSED);
        }

        if (!IsSingleCsrBlock(pem))
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
        }

        CertificateRequest request;
        try
        {
            // These options still verify the signature, so a CSR that was altered after it was signed is refused here.
            request = CertificateRequest.LoadSigningRequestPem(
                pem.Replace(LegacyCsrLabel, CsrLabel, StringComparison.Ordinal),
                HashAlgorithmName.SHA256,
                CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions);
        }
        catch (CryptographicException)
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
        }

        if (!HasStrongSignature(pem))
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_SIGNATURE_WEAK);
        }

        var commonName = ReadCommonName(request.SubjectName);
        if (commonName is null)
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
        }

        var key = ReadKey(request.PublicKey);
        if (key is null)
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_KEY_WEAK);
        }

        // The request is loaded with its requested extensions (the "unsafe" option only warns against copying them into a
        // certificate this side signs; here they are only read). They come back as plain X509Extension objects, so the subject
        // alternative name extension is found by its object identifier and its bytes are read as one.
        // The extension is parsed only here, after the signature check, so a signed CSR whose names are not well-formed ASN.1
        // is refused as invalid rather than failing the caller.
        List<string> names;
        try
        {
            names = request.CertificateExtensions
                .Where(extension => extension.Oid?.Value == SubjectAlternativeNameOid)
                .SelectMany(extension => new X509SubjectAlternativeNameExtension(extension.RawData, extension.Critical).EnumerateDnsNames())
                .Select(CertificateNameRules.Normalize)
                .Where(name => !string.Equals(name, commonName, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is CryptographicException or AsnContentException)
        {
            return Result<CsrInfo>.FailureCode(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
        }

        return Result<CsrInfo>.Success(new CsrInfo(commonName, names, key.Value.Algorithm, key.Value.Size));
    }

    /// <summary>
    /// Tells whether a certificate certifies the key a CSR asks for: their SubjectPublicKeyInfo structures are equal. A text
    /// that is not a readable certificate or CSR certifies nothing.
    /// </summary>
    /// <param name="certificatePem">The leaf certificate in PEM form.</param>
    /// <param name="csrPem">The CSR in PEM form, as it was stored.</param>
    /// <returns><see langword="true"/> when both name the same public key.</returns>
    public static bool CertifiesKeyOf(string? certificatePem, string? csrPem)
    {
        if (string.IsNullOrWhiteSpace(certificatePem) || string.IsNullOrWhiteSpace(csrPem))
        {
            return false;
        }

        try
        {
            using var certificate = X509Certificate2.CreateFromPem(certificatePem);
            var request = CertificateRequest.LoadSigningRequestPem(
                csrPem.Replace(LegacyCsrLabel, CsrLabel, StringComparison.Ordinal), HashAlgorithmName.SHA256, CertificateRequestLoadOptions.Default);

            return certificate.PublicKey.ExportSubjectPublicKeyInfo().AsSpan()
                .SequenceEqual(request.PublicKey.ExportSubjectPublicKeyInfo());
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Tells whether a text is one CSR PEM block and nothing else that PEM would read.</summary>
    /// <param name="pem">The text.</param>
    /// <returns><see langword="true"/> when it holds exactly one block, labelled as a CSR.</returns>
    private static bool IsSingleCsrBlock(string pem)
    {
        var count = 0;
        var rest = pem.AsSpan();
        while (PemEncoding.TryFind(rest, out var fields))
        {
            var label = rest[fields.Label].ToString();
            if (label is not (CsrLabel or LegacyCsrLabel))
            {
                return false;
            }

            count++;
            rest = rest[fields.Location.End..];
        }

        return count == 1;
    }

    /// <summary>
    /// Tells whether a CSR, whose signature already verified, is signed with a digest of SHA-256 or stronger. An authority
    /// refuses SHA-1 and weaker, so such a request is turned back before anything is ordered.
    /// </summary>
    /// <param name="pem">The text, known to hold exactly one CSR block.</param>
    /// <returns><see langword="true"/> when the signature algorithm is one the host accepts.</returns>
    private static bool HasStrongSignature(string pem)
    {
        try
        {
            var fields = PemEncoding.Find(pem);
            var der = Convert.FromBase64String(pem[fields.Base64Data]);

            // CertificationRequest ::= SEQUENCE { certificationRequestInfo, signatureAlgorithm AlgorithmIdentifier, signature BIT STRING }
            var request = new AsnReader(der, AsnEncodingRules.DER).ReadSequence();
            request.ReadEncodedValue();
            var algorithm = request.ReadSequence();
            var oid = algorithm.ReadObjectIdentifier();
            if (StrongSignatureOids.Contains(oid))
            {
                return true;
            }

            return oid == RsaPssOid && algorithm.HasData && HasStrongPssDigest(algorithm.ReadSequence());
        }
        catch (Exception ex) when (ex is AsnContentException or FormatException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Reads the digest of RSASSA-PSS parameters; an absent digest means SHA-1, which is refused.</summary>
    /// <param name="parameters">The RSASSA-PSS-params sequence.</param>
    /// <returns><see langword="true"/> when the digest is SHA-256 or stronger.</returns>
    private static bool HasStrongPssDigest(AsnReader parameters)
    {
        var hashTag = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
        if (!parameters.HasData || !parameters.PeekTag().HasSameClassAndValue(hashTag))
        {
            return false;
        }

        var hash = parameters.ReadSequence(hashTag).ReadSequence();
        return StrongDigestOids.Contains(hash.ReadObjectIdentifier());
    }

    /// <summary>Reads the single common name of a subject, lower case.</summary>
    /// <param name="subject">The subject.</param>
    /// <returns>The common name, or <see langword="null"/> when there is none or more than one.</returns>
    private static string? ReadCommonName(X500DistinguishedName subject)
    {
        var names = subject.EnumerateRelativeDistinguishedNames()
            .Where(rdn => !rdn.HasMultipleElements && rdn.GetSingleElementType().Value == CommonNameOid)
            .Select(rdn => rdn.GetSingleElementValue())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToList();

        return names.Count == 1 ? CertificateNameRules.Normalize(names[0]!) : null;
    }

    /// <summary>Reads the algorithm and size of a public key and checks the minimums.</summary>
    /// <param name="publicKey">The key.</param>
    /// <returns>The algorithm and size, or <see langword="null"/> when the key is of another algorithm or too small.</returns>
    private static (string Algorithm, int Size)? ReadKey(PublicKey publicKey)
    {
        using var rsa = publicKey.GetRSAPublicKey();
        if (rsa is not null)
        {
            return rsa.KeySize >= MinRsaKeySize ? ("RSA", rsa.KeySize) : null;
        }

        using var ec = publicKey.GetECDsaPublicKey();
        if (ec is not null)
        {
            return ec.KeySize >= MinEcKeySize ? ("EC", ec.KeySize) : null;
        }

        return null;
    }
}
