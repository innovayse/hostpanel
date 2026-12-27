using Innovayse.Hostpanel.Application.Campaigns.Commands.StartEmailCampaign;
using Innovayse.Hostpanel.Application.Campaigns.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Campaigns;
using Innovayse.Hostpanel.Domain.Campaigns.Enums;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Campaigns;

/// <summary>
/// A campaign saved with the sign-in filter while the product owned its accounts must not start once a sign-on provider does:
/// unknown sign-ins would widen its audience.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class StartEmailCampaignSignInTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The start is refused and the campaign stays scheduled with no recipient.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Start_SignInSegmentUnderSingleSignOn_IsRefused()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var campaign = EmailCampaign.Create(
            "Come back", "<p>Hello</p>", "admin-1", [new(CampaignFilterType.NotSignedInForDays, "30")]);
        campaign.Schedule(null, clock.UtcNow);
        context.EmailCampaigns.Add(campaign);
        await context.SaveChangesAsync(CancellationToken.None);
        var handler = new StartEmailCampaignHandler(
            context,
            scope.ServiceProvider.GetRequiredService<CampaignAudience>(),
            clock,
            new ConfigurationAuthModeProvider(isLocalMode: false));

        var result = await handler.HandleAsync(new StartEmailCampaignCommand(campaign.Id), CancellationToken.None);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.CAMPAIGN_SIGN_IN_UNAVAILABLE);
        (await context.EmailCampaigns.AsNoTracking().SingleAsync(c => c.Id == campaign.Id)).Status.Should().Be(CampaignStatus.Scheduled);
        (await context.EmailCampaignRecipients.AsNoTracking().AnyAsync(r => r.CampaignId == campaign.Id)).Should().BeFalse();
    }
}
