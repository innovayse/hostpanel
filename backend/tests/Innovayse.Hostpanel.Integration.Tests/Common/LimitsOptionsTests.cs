using Innovayse.Hostpanel.Application.Common.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Common;

/// <summary><see cref="LimitsOptions"/>: nothing is limited by default, which values the host accepts, and what it refuses at startup.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class LimitsOptionsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Nothing is limited by default, and that is valid.</summary>
    [Fact]
    public void Defaults_AreUnlimited()
    {
        var options = new LimitsOptions();

        options.MaxClients.Should().BeNull();
        options.MaxProducts.Should().BeNull();
        options.IsValid.Should().BeTrue();
    }

    /// <summary>A cap that is set is valid only as a positive whole number; unset is valid.</summary>
    /// <param name="cap">A configured cap, or <see langword="null"/> for none.</param>
    /// <param name="valid">Whether the host accepts it.</param>
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(int.MaxValue, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    public void IsValid_AcceptsOnlyAPositiveCapOrNone(int? cap, bool valid)
    {
        new LimitsOptions { MaxClients = cap }.IsValid.Should().Be(valid);
        new LimitsOptions { MaxProducts = cap }.IsValid.Should().Be(valid);
    }

    /// <summary>A zero or negative cap is refused when the API starts, naming the setting.</summary>
    /// <param name="key">The <c>Limits</c> setting.</param>
    /// <param name="value">The refused value.</param>
    [Theory]
    [InlineData("Limits:MaxClients", "0")]
    [InlineData("Limits:MaxClients", "-5")]
    [InlineData("Limits:MaxProducts", "0")]
    [InlineData("Limits:MaxProducts", "-5")]
    public void Startup_RefusesANonPositiveCap(string key, string value)
    {
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        var act = () => host.CreateClient();

        act.Should().Throw<OptionsValidationException>().WithMessage("*Limits:MaxClients*");
    }

    /// <summary>A cap in the configuration is bound, and an empty value, as the compose files pass it when the variable is unset, means no cap.</summary>
    [Fact]
    public void Startup_BindsACapAndTreatsAnEmptyValueAsNone()
    {
        using var capped = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Limits:MaxClients", "25");
            builder.UseSetting("Limits:MaxProducts", string.Empty);
        });
        _ = capped.CreateClient();

        var options = capped.Services.GetRequiredService<IOptions<LimitsOptions>>().Value;

        options.MaxClients.Should().Be(25);
        options.MaxProducts.Should().BeNull();
    }
}
