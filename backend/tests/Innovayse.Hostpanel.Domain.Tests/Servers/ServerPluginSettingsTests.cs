using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Domain.Tests.Servers;

/// <summary>Unit tests for <see cref="ServerPluginSettings"/>, the per-server values of a server's plugin.</summary>
public sealed class ServerPluginSettingsTests
{
    /// <summary>The stored values of a server with a port and a secret.</summary>
    private static readonly ServerPluginSettings Stored = ServerPluginSettings.Empty.Apply(
        new Dictionary<string, string> { ["apiPort"] = "2087", ["apiSecret"] = "s3cret" }, null);

    /// <summary>No values stores nothing.</summary>
    [Fact]
    public void Empty_StoresNothing()
    {
        ServerPluginSettings.Empty.Serialize().Should().BeNull();
        ServerPluginSettings.Parse(null).IsEmpty.Should().BeTrue();
    }

    /// <summary>A blank value keeps the stored one, a filled one replaces it, and a cleared key removes it.</summary>
    [Fact]
    public void Apply_BlankKeeps_FilledReplaces_ClearRemoves()
    {
        var next = Stored.Apply(new Dictionary<string, string> { ["apiPort"] = " 2088 ", ["apiSecret"] = " " }, ["missing"]);
        next.Values.Should().Equal(new Dictionary<string, string> { ["apiPort"] = "2088", ["apiSecret"] = "s3cret" });

        Stored.Apply(null, ["apiSecret"]).Values.Should().NotContainKey("apiSecret");
    }

    /// <summary>A key set and cleared in one save is set.</summary>
    [Fact]
    public void Apply_SetAndCleared_IsSet()
    {
        Stored.Apply(new Dictionary<string, string> { ["apiSecret"] = "new" }, ["apiSecret"]).Values["apiSecret"].Should().Be("new");
    }

    /// <summary>Values too long to store are refused.</summary>
    [Fact]
    public void Apply_TooLong_Throws()
    {
        var act = () => ServerPluginSettings.Empty.Apply(
            new Dictionary<string, string> { ["big"] = new string('x', ServerPluginSettings.MaxSerializedLength) }, null);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ServerErrors.PluginSettingsTooLong);
    }

    /// <summary>A check of a save answers nothing for too long values and the new set for fitting ones, without throwing.</summary>
    [Fact]
    public void TryApply_TooLong_ReturnsNull_AndFitting_ReturnsValues()
    {
        ServerPluginSettings.Empty
            .TryApply(new Dictionary<string, string> { ["big"] = new string('x', ServerPluginSettings.MaxSerializedLength) }, null)
            .Should().BeNull();
        ServerPluginSettings.Empty
            .TryApply(new Dictionary<string, string> { ["a"] = "b" }, null)!.Values["a"].Should().Be("b");
    }

    /// <summary>The stored form reads back the same, and the printed form never shows a value.</summary>
    [Fact]
    public void Serialize_RoundTrips_AndToStringHidesValues()
    {
        ServerPluginSettings.Parse(Stored.Serialize()).Should().Be(Stored);
        Stored.ToString().Should().NotContain("s3cret").And.Contain("apiSecret");
    }

    /// <summary>A server keeps only the keys its plugin declares.</summary>
    [Fact]
    public void Server_ConfigurePluginSettings_DropsUndeclaredKeys()
    {
        var server = Server.Create(
            new ServerDetails(
                "srv", "srv.example.test", null, null, "demo-panel", "root", ServerCredentials.None, true, null, false, false,
                0m, null, null, ServerNameServers.None, false),
            DateTimeOffset.UnixEpoch);

        server.ConfigurePluginSettings(["apiPort"], new Dictionary<string, string> { ["apiPort"] = "2087", ["old"] = "x" }, null);

        server.PluginSettings.Values.Should().Equal(new Dictionary<string, string> { ["apiPort"] = "2087" });
    }
}
