using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Extensions;
using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Integration.Tests.Admin.Servers;

/// <summary>
/// <see cref="ServerConnectionExtensions.ToPanelConnection"/> and <see cref="ServerMapper.ToConnection"/>: the connection a panel
/// plugin receives carries the server's address, SSL choice and credentials, no port (the host keeps none) and the stored password
/// only when the caller hands it over, and the connection details every built in provider receives never carry that password.
/// </summary>
public sealed class ServerConnectionExtensionsTests
{
    /// <summary>The mapper copies the address, SSL choice, user and secrets, leaves the port and account id out, and uses the password it is given.</summary>
    [Fact]
    public void ToPanelConnection_MapsTheServerAndTheGivenPassword()
    {
        var dto = new ServerConnectionDto(5, "srv", TestPanelModules.Primary, "panel.example.test", "203.0.113.9", "hash-value", "root", "token-value", true);

        var connection = dto.ToPanelConnection("stored-password");

        connection.ServerId.Should().Be(5);
        connection.Name.Should().Be("srv");
        connection.Hostname.Should().Be("panel.example.test");
        connection.IpAddress.Should().Be("203.0.113.9");
        connection.Port.Should().BeNull("the host keeps no panel port");
        connection.UseSsl.Should().BeTrue();
        connection.Username.Should().Be("root");
        connection.AccessHash.Should().Be("hash-value");
        connection.ApiToken.Should().Be("token-value");
        connection.AccountId.Should().BeNull();
        connection.Password.Should().Be("stored-password");
    }

    /// <summary>The plugin is handed the API address as the host name when the server has one, and the host name otherwise.</summary>
    [Fact]
    public void ToPanelConnection_UsesTheApiAddressAsTheHostname_WhenOneIsSet()
    {
        var withApiHost = new ServerConnectionDto(5, "srv", TestPanelModules.Primary, "panel.example.test", null, "hash-value", ApiHost: "10.77.0.1");
        var withoutApiHost = withApiHost with { ApiHost = null };
        var blankApiHost = withApiHost with { ApiHost = "  " };

        withApiHost.ToPanelConnection(null).Hostname.Should().Be("10.77.0.1");
        withoutApiHost.ToPanelConnection(null).Hostname.Should().Be("panel.example.test");
        blankApiHost.ToPanelConnection(null).Hostname.Should().Be("panel.example.test");
    }

    /// <summary>The server's own name travels beside a separate API address, and not when the API answers on it.</summary>
    [Fact]
    public void ToPanelConnection_CarriesThePublicHostname_OnlyWithASeparateApiAddress()
    {
        var withApiHost = new ServerConnectionDto(5, "srv", TestPanelModules.Primary, "panel.example.test", null, "hash-value", ApiHost: "10.77.0.1");

        withApiHost.ToPanelConnection(null).PublicHostname.Should().Be("panel.example.test");
        (withApiHost with { ApiHost = null }).ToPanelConnection(null).PublicHostname.Should().BeNull();
    }

    /// <summary>The per-server plugin settings reach the plugin, and neither the DTO nor the connection prints a value.</summary>
    [Fact]
    public void ToPanelConnection_CarriesThePluginSettings_AndPrintsNoValue()
    {
        var dto = new ServerConnectionDto(5, "srv", TestPanelModules.Primary, "panel.example.test", null, null)
        {
            PluginSettings = new Dictionary<string, string> { ["apiPort"] = "2087", ["apiSecret"] = "secret-value" },
        };

        var connection = dto.ToPanelConnection(null);

        connection.Settings.GetInt32("apiPort").Should().Be(2087);
        connection.Settings.Get("apiSecret").Should().Be("secret-value");
        dto.ToString().Should().NotContain("secret-value");
        connection.ToString().Should().NotContain("secret-value");
    }

    /// <summary>A server with no stored password maps a connection with none, and the secrets are masked when it is printed.</summary>
    [Fact]
    public void ToPanelConnection_NoPassword_IsNull_AndTheConnectionPrintsNoSecret()
    {
        var dto = new ServerConnectionDto(5, "srv", TestPanelModules.Primary, "panel.example.test", null, "hash-value", "root", "token-value");

        var connection = dto.ToPanelConnection(null);

        connection.Password.Should().BeNull();
        connection.UseSsl.Should().BeFalse();
        dto.ToPanelConnection("stored-password").ToString().Should().NotContain("stored-password").And.NotContain("hash-value").And.NotContain("token-value");
    }

    /// <summary>The entity's mapper carries the SSL choice and the API address, and no password: only a plugin call reads that.</summary>
    [Fact]
    public void ToConnection_CarriesTheSslChoice_AndNoPassword()
    {
        var server = Server.Create(
            new ServerDetails(
                "srv", "panel.example.test", null, null, TestPanelModules.Primary, "admin",
                new ServerCredentials("stored-password", "token-value", "hash-value"), true, null, false, false, 0m, null, null,
                ServerNameServers.None,
                false,
                "10.77.0.1"),
            TestMoments.Seeded);

        var dto = server.ToConnection();

        dto.UseSsl.Should().BeTrue();
        dto.ApiHost.Should().Be("10.77.0.1");
        dto.Module.Should().Be(TestPanelModules.Primary);
        dto.ToString().Should().NotContain("stored-password");
        typeof(ServerConnectionDto).GetProperties().Select(p => p.Name).Should().NotContain("Password");
    }
}
