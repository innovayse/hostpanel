using Innovayse.Hostpanel.Domain.Settings;

namespace Innovayse.Hostpanel.Domain.Tests.Settings;

/// <summary>Tests for <see cref="CertificateSettingKeys"/>: the revoke-on-termination switch, its shape, its audit and its default.</summary>
public class CertificateSettingKeysTests
{
    /// <summary>The switch seeds empty, so a new install follows the configured default.</summary>
    [Fact]
    public void RevokeOnTermination_SeedsEmpty()
    {
        CertificateSettingKeys.Defaults.Single(d => d.Key == CertificateSettingKeys.RevokeOnTermination).Value.Should().BeEmpty();
    }

    /// <summary>Only true or false (any case) are accepted, and they are stored lower case.</summary>
    /// <param name="value">The submitted value.</param>
    /// <param name="accepted">Whether it is accepted.</param>
    [Theory]
    [InlineData("true", true)]
    [InlineData("FALSE", true)]
    [InlineData("yes", false)]
    [InlineData("1", false)]
    public void Pattern_AcceptsOnlyTrueOrFalse(string value, bool accepted)
    {
        var pattern = CertificateSettingKeys.Patterns[CertificateSettingKeys.RevokeOnTermination];

        pattern.Regex.IsMatch(value).Should().Be(accepted);
        if (accepted)
        {
            pattern.Canonical(value).Should().Be(value.ToLowerInvariant());
        }
    }

    /// <summary>Every change of the switch is audited.</summary>
    [Fact]
    public void RevokeOnTermination_IsAudited()
    {
        CertificateSettingKeys.IsAudited(CertificateSettingKeys.RevokeOnTermination).Should().BeTrue();
        CertificateSettingKeys.IsAudited(PluginSettingKeys.HiddenSlotWidgets).Should().BeFalse();
    }

    /// <summary>A stored choice wins; a missing, empty or odd value follows the configured default.</summary>
    /// <param name="stored">The stored value.</param>
    /// <param name="configured">The configured default.</param>
    /// <param name="expected">The effective choice.</param>
    [Theory]
    [InlineData("true", false, true)]
    [InlineData("false", true, false)]
    [InlineData("", true, true)]
    [InlineData(null, false, false)]
    [InlineData("maybe", true, true)]
    public void ReadRevokeOnTermination_StoredWins_ElseConfigured(string? stored, bool configured, bool expected)
    {
        CertificateSettingKeys.ReadRevokeOnTermination(stored, configured).Should().Be(expected);
    }
}
