using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Integration.Tests.Admin.Servers;

/// <summary>
/// <see cref="ServerPluginSettingsRules"/>: a save is checked against the fields the plugin declares, and the form reads a plain
/// value as saved and a secret only as set.
/// </summary>
public sealed class ServerPluginSettingsRulesTests
{
    /// <summary>A port from 1 to 65535, a required API user, a mode select and a secret.</summary>
    private static readonly IReadOnlyList<ServerPluginSettingField> Fields =
    [
        new("apiPort", "API port", null, null, ServerPluginSettingKind.Number, false, 1, 65535, []),
        new("apiUser", "API user", null, null, ServerPluginSettingKind.Text, true, null, null, []),
        new("mode", "Mode", null, null, ServerPluginSettingKind.Select, false, null, null, [new("fast", "Fast")]),
        new("apiSecret", "API secret", null, null, ServerPluginSettingKind.Secret, false, null, null, []),
    ];

    /// <summary>What a server has saved.</summary>
    private static readonly ServerPluginSettings Stored = ServerPluginSettings.Empty.Apply(
        new Dictionary<string, string> { ["apiUser"] = "reseller", ["apiSecret"] = "s3cret" }, null);

    /// <summary>Values that fit their fields pass; a blank value keeps a stored required one.</summary>
    [Fact]
    public void IsValid_FittingValues_Pass()
    {
        var changes = new Dictionary<string, string> { ["apiPort"] = "2087", ["mode"] = "fast", ["apiUser"] = "", ["apiSecret"] = "" };

        ServerPluginSettingsRules.IsValid(Fields, Stored, changes, null).Should().BeTrue();
    }

    /// <summary>An unknown key, a number out of bounds, an unknown option, a cleared required field and an unknown clear are refused.</summary>
    /// <param name="key">The key sent.</param>
    /// <param name="value">The value sent, or <see langword="null"/> to clear the key instead.</param>
    [Theory]
    [InlineData("unknown", "x")]
    [InlineData("apiPort", "70000")]
    [InlineData("apiPort", "port")]
    [InlineData("mode", "slow")]
    [InlineData("apiUser", null)]
    [InlineData("unknown", null)]
    public void IsValid_BadSave_IsRefused(string key, string? value)
    {
        var changes = value is null ? null : new Dictionary<string, string> { [key] = value };
        string[]? clears = value is null ? [key] : null;

        ServerPluginSettingsRules.IsValid(Fields, Stored, changes, clears).Should().BeFalse();
    }

    /// <summary>A new server without the required value is refused.</summary>
    [Fact]
    public void IsValid_MissingRequired_IsRefused()
    {
        ServerPluginSettingsRules.IsValid(Fields, ServerPluginSettings.Empty, null, null).Should().BeFalse();
    }

    /// <summary>Values that each fit their field but together outgrow the stored form are refused, not thrown at the save.</summary>
    [Fact]
    public void IsValid_ValuesTooLongOnceStored_IsRefusedWithoutThrowing()
    {
        var fields = Enumerable.Range(0, 5)
            .Select(index => new ServerPluginSettingField($"text{index}", "Text", null, null, ServerPluginSettingKind.Text, false, null, null, []))
            .ToList();
        var changes = fields.ToDictionary(field => field.Key, _ => new string('x', ServerPluginSettingsRules.MaxValueLength));

        var act = () => ServerPluginSettingsRules.IsValid(fields, ServerPluginSettings.Empty, changes, null);

        act.Should().NotThrow().Subject.Should().BeFalse();
    }

    /// <summary>The form reads a plain value as saved and a secret only as set.</summary>
    [Fact]
    public void ForForm_HidesSecrets()
    {
        var form = ServerPluginSettingsRules.ForForm(Fields, Stored);

        form.Single(entry => entry.Field.Key == "apiUser").Value.Should().Be("reseller");
        var secret = form.Single(entry => entry.Field.Key == "apiSecret");
        secret.Value.Should().BeNull();
        secret.HasValue.Should().BeTrue();
        form.Single(entry => entry.Field.Key == "apiPort").HasValue.Should().BeFalse();
    }
}
