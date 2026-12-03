using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Certificates;

/// <summary>Tests of <see cref="CsrInspector"/> and <see cref="CertificateRequestChecker"/>: pure checks, no database.</summary>
public sealed class CertificateRequestCheckTests
{
    /// <summary>A single name domain validation product.</summary>
    private static readonly CertificateProductDto Single = new("dv", "DV", CertificateValidationLevel.Domain, CertificateCoverage.Single, 0, [12], null, null);

    /// <summary>A multi name organization validation product.</summary>
    private static readonly CertificateProductDto MultiOv = new("ov", "OV", CertificateValidationLevel.Organization, CertificateCoverage.MultiDomain, 3, [12], null, null);

    /// <summary>A multi name domain validation product.</summary>
    private static readonly CertificateProductDto MultiDv = new("mdv", "MDV", CertificateValidationLevel.Domain, CertificateCoverage.MultiDomain, 3, [12], null, null);

    /// <summary>A wildcard product.</summary>
    private static readonly CertificateProductDto Wildcard = new("wc", "WC", CertificateValidationLevel.Domain, CertificateCoverage.Wildcard, 0, [12], null, null);

    // Fixed CSRs made with openssl, with throwaway keys that were discarded. .NET on Linux refuses to sign with SHA-1,
    // so these weak signatures cannot be built at run time. Each verifies, subject CN=example.com.

    /// <summary>An RSA 2048 CSR signed with sha1WithRSAEncryption (PKCS#1 v1.5).</summary>
    private const string RsaSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIICWzCCAUMCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wggEiMA0GCSqGSIb3
        DQEBAQUAA4IBDwAwggEKAoIBAQC+OAKo04lD2iS7mmF8vIfBaVBctUqfyoD3unau
        skLWzFiuRBHnp3iis/82sNhK9REwaEmz8i6eWh11mRcZCgJMmmzShjTOf7Z9gDz1
        1gU9v2B6g2ZCXSoZKIs4aIc541yghYTgqEChynEaP2fmJr0LzgwxPPIN9/cLuICo
        OcnGGgJ1lqMUz+58ERCnYZruVTzTg0uVp5H2sgxISDvRdFtp5iLPf5KpPDuBT2kP
        v9PxeWAW7sxuMWzhDjQV5MgUkK8lJ6s44hRML7bCmY2SZgj7+AMKKymsTmrAAOK/
        Qlq+gUkX1hUNoQfkdDvIZzejiKeiZJa8lGoE6rHxhNMhOoLVAgMBAAGgADANBgkq
        hkiG9w0BAQUFAAOCAQEAsObSABKhXWbf1QdcoOk/4D3h7NMKtDYxhIDv6gW3X810
        147G/AFvG1/lpEKcdMYtUQ2oxlYT+atWq3WL+xi1sY3EL6G7nXiXxLf928ORxkSd
        y7vKZdZi3g8ISokTT/XaU7hAmAJBKrbDxdtK1F43o2R613cMJvacEfTY2KO4JF65
        dD5k8zvd4qgu9Yvx4jOTqy1sOKG1Fpkwtk6fvHoYkV3+RM8HB0z2MzJDmaxY2W1u
        +qMCGbv3AgziSJJ4L6WuNQZZkdznEzuH1TB5Z903SPhNCUzmsM3Bu66BNytqQd+X
        T4gfiggTtWfnVx9YHbDbpnfYWAKreROk1VgtysIlDw==
        -----END CERTIFICATE REQUEST-----
        """;

    /// <summary>A P-256 CSR signed with ecdsa-with-SHA1.</summary>
    private const string EcdsaSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIHQMHgCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wWTATBgcqhkjOPQIBBggq
        hkjOPQMBBwNCAAQUBd1v3mXTS2lUbBi9/Late01mHMqoinSnK66p0xRnqgncGikM
        7fMbJ2HtPqt0nUTkMpMF6AmRlIbNu/QLsmGFoAAwCQYHKoZIzj0EAQNJADBGAiEA
        vk4Ueqrjd7MAuZZWOOXyBmrzjJB45S1BRwOvhf+ibRICIQDJ4x+tNk09deaEUUQD
        2FFeB3TDnbmERMvPqBDv9Zqx0g==
        -----END CERTIFICATE REQUEST-----
        """;

    /// <summary>An RSA 2048 CSR signed with RSASSA-PSS and a SHA-1 digest.</summary>
    private const string PssSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIICWzCCAUMCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wggEiMA0GCSqGSIb3
        DQEBAQUAA4IBDwAwggEKAoIBAQCnGi9Uh+wtCTOO05ARsJxT99XlLhx9+nP1Nte7
        08tpwiD3qkBdUwaL80lnLkYtLBKVglaAsIaszzBIyh4hYkogsP7H2pkBp2cjFRKh
        O7UoEhooXOtbDhJVlVVimXuZ3mofW7pqU0i9UAOCi7HZVrZx6bBAuzpSOv/wRTxd
        ZfDq1TUz1dotBpO4CjMM/AUTdNHx1uE9/W/taUGFXiN5A9RJhoYxOnrMNgX7wGdX
        ZeXQ/8dA7UjyxkA4nNOikfH/yZA0tor45mIInAw8gYHBMtQhuaDjOiagiH4Iirzu
        VaiWj9pT3WzPq6xMqNjgBBPyIXH7uiPpMl3Q8BcFrPtlBrLlAgMBAAGgADANBgkq
        hkiG9w0BAQowAAOCAQEAFab1kvlMgHw39Lxv2laI1oZTncqlmtbRS2KgWvN7OtJo
        h+PXQYxxvpcnXz8aQ31NKLCcQEWBd+LW0/htVeqNPyL3NDiAkY6oY2+iEtW5tDhe
        FJqzyAWmxpjS4YZCMNK7B/XSgaZi/+9/6wcpHdi4d1y5CtbXx/OKdjWoc86clKlE
        Xtj7kH36iqkuxCpVXi5/JupqFYuvCCi46i5Ct3U3efqEM+vkx8tWtskTSU5zGplG
        LZ8lkyoHBAQtTdTVbcIQt1XV+bpfUoJlEVeU/3WLpxcy+rzOpTD/TTR63vvvCnwB
        ucPtSaQdc+blwDEJj4a9Wfvd+9Twzt6qXfFq1TAQIA==
        -----END CERTIFICATE REQUEST-----
        """;

    /// <summary>A CSR with a 2048 bit RSA key reads its common name and names.</summary>
    [Fact]
    public void Inspect_ValidRsaCsr_ReadsNames()
    {
        var result = CsrInspector.Inspect(Csr(RSA.Create(2048), "Example.com", "www.example.com", "example.com"));

        result.IsSuccess.Should().BeTrue();
        result.Value!.CommonName.Should().Be("example.com");
        result.Value.Sans.Should().Equal("www.example.com");
        result.Value.KeyAlgorithm.Should().Be("RSA");
    }

    /// <summary>A 1024 bit key is too weak.</summary>
    [Fact]
    public void Inspect_WeakKey_Refused()
    {
        CsrInspector.Inspect(Csr(RSA.Create(1024), "example.com")).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_KEY_WEAK);
    }

    /// <summary>A P-256 key is accepted.</summary>
    [Fact]
    public void Inspect_EcKey_Accepted()
    {
        CsrInspector.Inspect(Csr(ECDsa.Create(ECCurve.NamedCurves.nistP256), "example.com")).IsSuccess.Should().BeTrue();
    }

    /// <summary>A real CSR signed with SHA-1 verifies but is refused as a weak signature, for RSA and for ECDSA.</summary>
    [Fact]
    public void Inspect_Sha1Signature_Refused()
    {
        CsrInspector.Inspect(RsaSha1Csr).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_SIGNATURE_WEAK);
        CsrInspector.Inspect(EcdsaSha1Csr).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_SIGNATURE_WEAK);
    }

    /// <summary>SHA-384 and SHA-512 signatures are accepted.</summary>
    [Fact]
    public void Inspect_StrongerSignatures_Accepted()
    {
        CsrInspector.Inspect(Csr(RSA.Create(2048), HashAlgorithmName.SHA512, "example.com")).IsSuccess.Should().BeTrue();
        CsrInspector.Inspect(Csr(ECDsa.Create(ECCurve.NamedCurves.nistP384), HashAlgorithmName.SHA384, "example.com")).IsSuccess.Should().BeTrue();
    }

    /// <summary>An RSASSA-PSS signature is judged by the digest in its parameters.</summary>
    [Fact]
    public void Inspect_PssSignature_JudgedByDigest()
    {
        using var strong = RSA.Create(2048);
        var sha256 = new CertificateRequest("CN=example.com", strong, HashAlgorithmName.SHA256, RSASignaturePadding.Pss).CreateSigningRequestPem();
        CsrInspector.Inspect(sha256).IsSuccess.Should().BeTrue();

        CsrInspector.Inspect(PssSha1Csr).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_SIGNATURE_WEAK);
    }

    /// <summary>A pasted private key is refused with its own code.</summary>
    [Fact]
    public void Inspect_PrivateKey_Refused()
    {
        using var rsa = RSA.Create(2048);
        CsrInspector.Inspect(rsa.ExportPkcs8PrivateKeyPem()).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_PRIVATE_KEY_REFUSED);
    }

    /// <summary>Garbage and a tampered CSR are refused.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("not a csr")]
    [InlineData("-----BEGIN CERTIFICATE REQUEST-----\nAAAA\n-----END CERTIFICATE REQUEST-----")]
    public void Inspect_Invalid_Refused(string text)
    {
        CsrInspector.Inspect(text).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_INVALID);
    }

    /// <summary>A certificate of the CSR's key certifies it; one of another key does not, whatever names it carries.</summary>
    [Fact]
    public void CertifiesKeyOf_ComparesPublicKeys()
    {
        using var key = RSA.Create(2048);
        using var other = RSA.Create(2048);
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var csr = new CertificateRequest("CN=example.com", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSigningRequestPem();
        var ecCsr = new CertificateRequest("CN=example.com", ec, HashAlgorithmName.SHA256).CreateSigningRequestPem();

        CsrInspector.CertifiesKeyOf(SelfSigned(new CertificateRequest("CN=other.example.com", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)), csr)
            .Should().BeTrue();
        CsrInspector.CertifiesKeyOf(SelfSigned(new CertificateRequest("CN=example.com", other, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)), csr)
            .Should().BeFalse();
        CsrInspector.CertifiesKeyOf(SelfSigned(new CertificateRequest("CN=example.com", ec, HashAlgorithmName.SHA256)), ecCsr).Should().BeTrue();
        CsrInspector.CertifiesKeyOf(SelfSigned(new CertificateRequest("CN=example.com", ec, HashAlgorithmName.SHA256)), csr).Should().BeFalse();
    }

    /// <summary>Text that is not a readable certificate or CSR certifies nothing.</summary>
    [Fact]
    public void CertifiesKeyOf_Unreadable_False()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=example.com", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var csr = request.CreateSigningRequestPem();
        var certificate = SelfSigned(request);

        CsrInspector.CertifiesKeyOf("-----BEGIN CERTIFICATE-----", csr).Should().BeFalse();
        CsrInspector.CertifiesKeyOf(certificate, "not a csr").Should().BeFalse();
        CsrInspector.CertifiesKeyOf(null, csr).Should().BeFalse();
        CsrInspector.CertifiesKeyOf(certificate, null).Should().BeFalse();
    }

    /// <summary>Listed names that differ from the CSR are refused.</summary>
    [Fact]
    public void Check_SansMismatch_Refused()
    {
        var csr = new CsrInfo("example.com", ["www.example.com"], "RSA", 2048);

        CertificateRequestChecker.Check(Single, csr, ["shop.example.com"], CertificateDcvMethod.Cname, null, null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_CSR_SANS_MISMATCH);
    }

    /// <summary>A single name product takes the www twin and nothing more.</summary>
    [Fact]
    public void Check_SingleWithTwin_Accepted_OtherRefused()
    {
        CertificateRequestChecker.Check(Single, new CsrInfo("example.com", ["www.example.com"], "RSA", 2048), ["www.example.com"], CertificateDcvMethod.Cname, null, null)
            .IsSuccess.Should().BeTrue();
        CertificateRequestChecker.Check(Single, new CsrInfo("example.com", ["shop.example.com"], "RSA", 2048), ["shop.example.com"], CertificateDcvMethod.Cname, null, null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_TOO_MANY_NAMES);
    }

    /// <summary>HTTP validation cannot prove a wildcard; a wildcard needs a wildcard product.</summary>
    [Fact]
    public void Check_Wildcard_Rules()
    {
        var csr = new CsrInfo("*.example.com", [], "RSA", 2048);

        CertificateRequestChecker.Check(Wildcard, csr, [], CertificateDcvMethod.Http, null, null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_DCV_METHOD_NOT_ALLOWED);
        CertificateRequestChecker.Check(Single, csr, [], CertificateDcvMethod.Cname, null, null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_NAME_INVALID);
        CertificateRequestChecker.Check(Wildcard, csr, [], CertificateDcvMethod.Cname, null, null).IsSuccess.Should().BeTrue();
    }

    /// <summary>The approver must be at the domain or a parent.</summary>
    [Fact]
    public void Check_Approver_MustBeAtDomain()
    {
        var csr = new CsrInfo("shop.example.com", [], "RSA", 2048);

        CertificateRequestChecker.Check(Single, csr, [], CertificateDcvMethod.Email, "admin@example.com", null).IsSuccess.Should().BeTrue();
        CertificateRequestChecker.Check(Single, csr, [], CertificateDcvMethod.Email, "admin@other.com", null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
    }

    /// <summary>Each name may have its own approver, at that name or a parent; the map is kept lower case.</summary>
    [Fact]
    public void Check_ApproverPerName_AtEachNameOrParent_IsAccepted()
    {
        var csr = new CsrInfo("example.com", ["shop.example.org"], "RSA", 2048);
        var approvers = new Dictionary<string, string> { ["Shop.Example.org"] = "Admin@Example.org" };

        var result = CertificateRequestChecker.Check(MultiDv, csr, ["shop.example.org"], CertificateDcvMethod.Email, "admin@example.com", null, approvers);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ApproverEmails.Should().Equal(new Dictionary<string, string> { ["shop.example.org"] = "admin@example.org" });
    }

    /// <summary>A name the map does not list falls back to the shared approver, which must then be at that name or a parent too.</summary>
    [Fact]
    public void Check_SharedApprover_NotAtAnUnlistedName_IsRefused()
    {
        var csr = new CsrInfo("example.com", ["shop.example.org"], "RSA", 2048);

        CertificateRequestChecker.Check(MultiDv, csr, ["shop.example.org"], CertificateDcvMethod.Email, "admin@example.com", null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
    }

    /// <summary>An approver that is not at its name or a parent, or a name that is not the request's, is refused.</summary>
    [Fact]
    public void Check_ApproverPerName_WrongDomainOrUnknownName_IsRefused()
    {
        var csr = new CsrInfo("example.com", ["shop.example.org"], "RSA", 2048);
        var wrongDomain = new Dictionary<string, string> { ["shop.example.org"] = "admin@example.com" };
        var unknownName = new Dictionary<string, string> { ["shop.example.org"] = "admin@example.org", ["mail.example.net"] = "admin@example.net" };

        CertificateRequestChecker.Check(MultiDv, csr, ["shop.example.org"], CertificateDcvMethod.Email, "admin@example.com", null, wrongDomain)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
        CertificateRequestChecker.Check(MultiDv, csr, ["shop.example.org"], CertificateDcvMethod.Email, "admin@example.com", null, unknownName)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
    }

    /// <summary>A method other than e-mail drops the approver map.</summary>
    [Fact]
    public void Check_DnsTxt_DropsApprovers()
    {
        var csr = new CsrInfo("example.com", [], "RSA", 2048);
        var approvers = new Dictionary<string, string> { ["example.com"] = "admin@example.com" };

        var result = CertificateRequestChecker.Check(Single, csr, [], CertificateDcvMethod.DnsTxt, null, null, approvers);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ApproverEmail.Should().BeNull();
        result.Value.ApproverEmails.Should().BeNull();
    }

    /// <summary>An organization validation product needs the organization.</summary>
    [Fact]
    public void Check_Ov_RequiresOrganization()
    {
        CertificateRequestChecker.Check(MultiOv, new CsrInfo("example.com", [], "RSA", 2048), [], CertificateDcvMethod.Cname, null, null)
            .ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_ORGANIZATION_REQUIRED);
    }

    /// <summary>Builds a signed CSR.</summary>
    /// <param name="key">The key; disposed.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The DNS names of the SAN extension.</param>
    /// <returns>The PEM text.</returns>
    private static string Csr(AsymmetricAlgorithm key, string commonName, params string[] sans) =>
        Csr(key, HashAlgorithmName.SHA256, commonName, sans);

    /// <summary>Builds a CSR signed with a given digest.</summary>
    /// <param name="key">The key; disposed.</param>
    /// <param name="hash">The digest of the signature.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The DNS names of the SAN extension.</param>
    /// <returns>The PEM text.</returns>
    private static string Csr(AsymmetricAlgorithm key, HashAlgorithmName hash, string commonName, params string[] sans)
    {
        using (key)
        {
            var subject = new X500DistinguishedName("CN=" + commonName);
            var request = key is RSA rsa
                ? new CertificateRequest(subject, rsa, hash, RSASignaturePadding.Pkcs1)
                : new CertificateRequest(subject, (ECDsa)key, hash);
            if (sans.Length > 0)
            {
                var builder = new SubjectAlternativeNameBuilder();
                foreach (var name in sans)
                {
                    builder.AddDnsName(name);
                }

                request.CertificateExtensions.Add(builder.Build());
            }

            return request.CreateSigningRequestPem();
        }
    }

    /// <summary>Builds a self-signed certificate from a request, standing in for one an authority issues.</summary>
    /// <param name="request">The request whose key is certified.</param>
    /// <returns>The certificate in PEM form, without its key.</returns>
    private static string SelfSigned(CertificateRequest request)
    {
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.ExportCertificatePem();
    }
}
