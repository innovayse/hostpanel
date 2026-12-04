using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fraud;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Fraud.Common;
using Innovayse.Hostpanel.Domain.Fraud.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// <see cref="PluginFraudScoringProvider"/>: the enabled plugins that declare the fraud scoring capability are asked in id
/// order until one answers, and every failure of a plugin fails open, against Postgres.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PluginFraudScoringProviderTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The context every test asks about.</summary>
    private static readonly FraudProviderContext Request =
        new(FraudCheckKind.Registration, "198.51.100.7", "  Ada@Example.COM ", "am");

    /// <summary>The first enabled plugin that answers decides; its reasons are mapped and its country kept.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ScoreAsync_FirstAnsweringPluginInIdOrder_IsMapped()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var silent = PluginActivationTestSeeds.NewId("a-score");
        var answering = PluginActivationTestSeeds.NewId("b-score");
        var later = PluginActivationTestSeeds.NewId("c-score");
        ScriptedFraudScoringPlugin.Script[answering] = _ => Task.FromResult<FraudScore?>(
            FraudScore.Create(70, [FraudScoreReason.HighRisk, FraudScoreReason.AnonymousIp], "us"));
        ScriptedFraudScoringPlugin.Script[later] = _ => Task.FromResult<FraudScore?>(FraudScore.Create(5, [], null));
        var provider = await ProviderAsync(db, [silent, answering, later], [silent, answering, later]);

        var assessment = await provider.ScoreAsync(Request, CancellationToken.None);

        assessment!.Score.Should().Be(70);
        assessment.IpCountry.Should().Be("US");
        assessment.Reasons.Should().Equal(FraudReasonCode.ProviderHighRisk, FraudReasonCode.AnonymousIp);
        ScriptedFraudScoringPlugin.Asked.ContainsKey(later).Should().BeFalse("the first answer is kept");
        var asked = ScriptedFraudScoringPlugin.Asked[answering].Single();
        asked.Event.Should().Be(FraudScoringEvent.Registration);
        asked.IpAddress.Should().Be("198.51.100.7");
        asked.Email.Should().Be("ada@example.com");
        asked.EmailDomain.Should().Be("example.com");
        asked.BillingCountry.Should().Be("AM");
        asked.Billing.Should().BeNull();
        asked.OrderReference.Should().BeNull();
    }

    /// <summary>A plugin that throws or runs past the time limit is skipped, and the next one is asked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ScoreAsync_FaultingAndSlowPlugins_AreSkipped()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var throwing = PluginActivationTestSeeds.NewId("a-score");
        var slow = PluginActivationTestSeeds.NewId("b-score");
        var answering = PluginActivationTestSeeds.NewId("c-score");
        ScriptedFraudScoringPlugin.Script[throwing] = _ => throw new InvalidOperationException("ada@example.com");
        ScriptedFraudScoringPlugin.Script[slow] = async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return null;
        };
        ScriptedFraudScoringPlugin.Script[answering] = _ => Task.FromResult<FraudScore?>(FraudScore.Create(20, [], null));
        var provider = await ProviderAsync(db, [throwing, slow, answering], [throwing, slow, answering]);

        var assessment = await provider.ScoreAsync(Request, CancellationToken.None);

        assessment!.Score.Should().Be(20);
    }

    /// <summary>A disabled plugin and a plugin without the capability are never asked; with none left there is no answer.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ScoreAsync_NoEnabledScoringPlugin_ReturnsNull()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var disabled = PluginActivationTestSeeds.NewId("a-score");
        var undeclared = PluginActivationTestSeeds.NewId("b-plain");
        ScriptedFraudScoringPlugin.Script[disabled] = _ => Task.FromResult<FraudScore?>(FraudScore.Create(99, [], null));
        ScriptedFraudScoringPlugin.Script[undeclared] = _ => Task.FromResult<FraudScore?>(FraudScore.Create(99, [], null));
        var registry = PluginActivationTestSeeds.Registry(
            PluginCapabilitySeeds.Plugin(disabled, PluginType.App, typeof(ScriptedFraudScoringPlugin), PluginCapabilities.FraudScoring),
            PluginActivationTestSeeds.Plugin(undeclared, PluginType.App, typeof(ScriptedFraudScoringPlugin)));
        await PluginActivationTestSeeds.EnableAsync(db, undeclared);
        var provider = new PluginFraudScoringProvider(
            PluginActivationTestSeeds.Activator(factory, db), registry, NullLogger<PluginFraudScoringProvider>.Instance);

        var assessment = await provider.ScoreAsync(Request, CancellationToken.None);

        assessment.Should().BeNull();
        ScriptedFraudScoringPlugin.Asked.ContainsKey(disabled).Should().BeFalse();
        ScriptedFraudScoringPlugin.Asked.ContainsKey(undeclared).Should().BeFalse();
    }

    /// <summary>A malformed answer built through the constructor is dropped; a malformed country alone is dropped.</summary>
    [Fact]
    public void ToAssessment_ChecksTheAnswer()
    {
        PluginFraudScoringProvider.ToAssessment(new FraudScore(101, [], null)).Should().BeNull();
        PluginFraudScoringProvider.ToAssessment(new FraudScore(-1, [], null)).Should().BeNull();

        var kept = PluginFraudScoringProvider.ToAssessment(new FraudScore(40, [(FraudScoreReason)99, FraudScoreReason.AnonymousIp], "USA"));

        kept!.Score.Should().Be(40);
        kept.Reasons.Should().Equal(FraudReasonCode.AnonymousIp);
        kept.IpCountry.Should().BeNull();
    }

    /// <summary>An order is told as an order, and an address without a domain gives no domain.</summary>
    [Fact]
    public void ToPluginContext_OrderWithoutDomain()
    {
        var context = PluginFraudScoringProvider.ToPluginContext(
            new FraudProviderContext(FraudCheckKind.Order, "2001:db8::1", "no-at-sign", null));

        context.Event.Should().Be(FraudScoringEvent.Order);
        context.EmailDomain.Should().BeNull();
        context.BillingCountry.Should().BeNull();
    }

    /// <summary>The capability may be carried by any plugin type.</summary>
    [Fact]
    public void Capability_IsAllowedOnAnyType()
    {
        var plugin = PluginCapabilitySeeds.Plugin("any-score", PluginType.App, typeof(ScriptedFraudScoringPlugin), PluginCapabilities.FraudScoring);

        PluginCapabilityRules.Validate(plugin.Manifest).Should().BeNull();
        PluginCapabilityRules.FirstUnimplemented(plugin.Manifest, typeof(ScriptedFraudScoringPlugin)).Should().BeNull();
        PluginCapabilityRules.FirstUnimplemented(plugin.Manifest, typeof(ConfigurationCapturingFulfilmentPlugin))
            .Should().Be(PluginCapabilities.FraudScoring);
    }

    /// <summary>Builds the provider over scoring plugins with a short time limit.</summary>
    /// <param name="db">The data context the activator reads settings from.</param>
    /// <param name="ids">The scoring plugins loaded.</param>
    /// <param name="enabled">The ones switched on.</param>
    /// <returns>The provider.</returns>
    private async Task<PluginFraudScoringProvider> ProviderAsync(AppDbContext db, string[] ids, string[] enabled)
    {
        var registry = PluginActivationTestSeeds.Registry([.. ids.Select(id =>
            PluginCapabilitySeeds.Plugin(id, PluginType.App, typeof(ScriptedFraudScoringPlugin), PluginCapabilities.FraudScoring))]);
        await PluginActivationTestSeeds.EnableAsync(db, enabled);
        return new PluginFraudScoringProvider(
            PluginActivationTestSeeds.Activator(factory, db),
            registry,
            NullLogger<PluginFraudScoringProvider>.Instance,
            TimeSpan.FromMilliseconds(500));
    }
}
