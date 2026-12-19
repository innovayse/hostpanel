using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Security;

/// <summary>
/// The Data Protection key ring lives in the database, so two hosts on one database read each
/// other's protected payloads: a two-factor challenge issued by one instance, or before a redeploy,
/// is still readable by the instance that receives the code.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host the two hosts are derived from.</param>
public sealed class SharedDataProtectionKeyRingTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The purpose both hosts protect and unprotect under.</summary>
    private const string Purpose = "Hostpanel.Tests.SharedKeyRing";

    /// <summary>The payload the first host protects.</summary>
    private const string Payload = "shared-key-ring-payload";

    /// <summary>
    /// A payload protected by one host is unprotected by a second host with its own service
    /// provider and its own in-memory key cache, and the key both used is a row in the database.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PayloadProtectedByOneHost_IsUnprotectedByASecondHostOnTheSameDatabase()
    {
        using var first = SeparateHost();
        using var second = SeparateHost();

        var token = first.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(Purpose)
            .Protect(Payload);

        var read = second.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(Purpose)
            .Unprotect(token);

        read.Should().Be(Payload);
        using var scope = second.Services.CreateScope();
        var keys = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .DataProtectionKeys
            .AsNoTracking()
            .CountAsync();
        keys.Should().BePositive("the key ring is persisted in the database, not on the host");
    }

    /// <summary>With a certificate configured, every key is encrypted with it before it is stored.</summary>
    [Fact]
    public void ConfiguredCertificate_EncryptsTheStoredKeys()
    {
        using var certificate = CreateKeyRingCertificate();
        using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DataProtection:Certificate", Convert.ToBase64String(certificate.Export(X509ContentType.Pkcs12, "secret")));
            builder.UseSetting("DataProtection:CertificatePassword", "secret");
        });

        var keyManagement = host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;

        keyManagement.XmlEncryptor.Should().BeOfType<CertificateXmlEncryptor>();
    }

    /// <summary>A certificate that is not a readable archive refuses startup rather than storing keys unencrypted.</summary>
    [Fact]
    public void UnreadableCertificate_RefusesStartup()
    {
        using var host = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DataProtection:Certificate", Convert.ToBase64String("not an archive"u8.ToArray())));

        var start = () => host.Services;

        start.Should().Throw<InvalidOperationException>().WithMessage("*DataProtection:Certificate*");
    }

    /// <summary>Creates a self-signed certificate with its private key, as an operator would for the key ring.</summary>
    /// <returns>The certificate; the caller disposes it.</returns>
    private static X509Certificate2 CreateKeyRingCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=hostpanel-keyring-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
    }

    /// <summary>
    /// Derives a host of its own from the shared factory: same configuration and database, a
    /// separate service provider, so nothing in memory is shared with any other derived host.
    /// </summary>
    /// <returns>The derived host; the caller disposes it.</returns>
    private WebApplicationFactory<Program> SeparateHost()
    {
        return factory.WithWebHostBuilder(_ => { });
    }
}
