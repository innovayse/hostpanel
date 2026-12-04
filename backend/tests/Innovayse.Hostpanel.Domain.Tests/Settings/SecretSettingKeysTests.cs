using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Domain.Settings.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Settings;

/// <summary>
/// Tests for <see cref="SecretSettingKeys"/>: which setting keys are write only. A key wrongly
/// classified as plain is sent to the browser, so the cases cover every credential the built-in
/// integrations and plugins store, and the public keys that must stay readable.
/// </summary>
public class SecretSettingKeysTests
{
    /// <summary>Every credential field of the payment gateways, registrars, panels, SMTP and plugins is secret.</summary>
    /// <param name="key">The full setting key.</param>
    [Theory]
    [InlineData("integration:gateway:secret_key")]
    [InlineData("integration:gateway:webhook_secret")]
    [InlineData("integration:example-gateway:client_secret")]
    [InlineData("integration:example-registrar:api_key")]
    [InlineData("integration:example-registrar:password")]
    [InlineData("integration:example-panel:api_token")]
    [InlineData("integration:smtp:password")]
    [InlineData("integration:example-fraud:license_key")]
    [InlineData("integration:example-panel:access_hash")]
    [InlineData("integration:example-gateway:password")]
    [InlineData("INTEGRATION:Gateway:SECRET_KEY")]
    [InlineData(SecretSettingKeys.SetupToken)]
    public void IsSecret_CredentialKeys_AreSecret(string key)
    {
        Assert.True(SecretSettingKeys.IsSecret(key));
    }

    /// <summary>Identifiers, hosts, flags and public widget tokens stay readable.</summary>
    /// <param name="key">The full setting key.</param>
    [Theory]
    [InlineData("integration:gateway:publishable_key")]
    [InlineData("integration:gateway:is_enabled")]
    [InlineData("integration:example-gateway:client_id")]
    [InlineData("integration:example-registrar:email")]
    [InlineData("integration:example-panel:host")]
    [InlineData("integration:example-panel:hostname")]
    [InlineData(PortalSettingKeys.ChatWebsiteToken)]
    [InlineData(PortalSettingKeys.SiteName)]
    [InlineData("password")]
    [InlineData("integration:password")]
    public void IsSecret_PlainKeys_AreNotSecret(string key)
    {
        Assert.False(SecretSettingKeys.IsSecret(key));
    }

    /// <summary>No key the storefront reads anonymously is a secret.</summary>
    [Fact]
    public void Public_NamesNoSecret()
    {
        foreach (var key in PortalSettingKeys.Public)
        {
            Assert.False(SecretSettingKeys.IsSecret(key), key);
        }
    }

    /// <summary>The manifest type and the catalogue type both mark a secret field; other types do not.</summary>
    [Fact]
    public void IsSecretFieldType_RecognisesBothSecretTypes()
    {
        Assert.True(SecretSettingKeys.IsSecretFieldType(IntegrationFieldType.Secret));
        Assert.True(SecretSettingKeys.IsSecretFieldType(IntegrationFieldType.Password));
        Assert.False(SecretSettingKeys.IsSecretFieldType(IntegrationFieldType.Text));
        Assert.False(SecretSettingKeys.IsSecretFieldType(IntegrationFieldType.TextArea));
    }
}
