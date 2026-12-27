using Innovayse.Hostpanel.Application.Campaigns.Commands.ScheduleEmailCampaign;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Campaigns;
using Innovayse.Hostpanel.Domain.Campaigns.Enums;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Campaigns;

/// <summary>
/// A draft saved with the sign-in filter while the product owned its accounts is refused when staff schedule it under a sign-on
/// provider, where they can read why, and not only when the job would start it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ScheduleEmailCampaignSignInTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The schedule is refused and the campaign stays a draft.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Schedule_SignInSegmentUnderSingleSignOn_IsRefused()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var campaign = EmailCampaign.Create(
            "Come back", "<p>Hello</p>", "admin-1", [new(CampaignFilterType.NotSignedInForDays, "30")]);
        context.EmailCampaigns.Add(campaign);
        await context.SaveChangesAsync(CancellationToken.None);
        var handler = new ScheduleEmailCampaignHandler(
            context,
            clock,
            new ConfigurationAuthModeProvider(isLocalMode: false));

        var result = await handler.HandleAsync(new ScheduleEmailCampaignCommand(campaign.Id, null), CancellationToken.None);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.CAMPAIGN_SIGN_IN_UNAVAILABLE);
        (await context.EmailCampaigns.AsNoTracking().SingleAsync(c => c.Id == campaign.Id)).Status.Should().Be(CampaignStatus.Draft);
    }
}
