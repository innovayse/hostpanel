using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Rendering;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.Tracking;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// Tests for <c>GatewayReversalSurplusShortfallAdminHandler</c>: a reversed payment whose credited surplus the balance no
/// longer fully holds mails the configured staff address with the shortfall, and seeds the template on first use.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GatewayReversalSurplusShortfallAdminHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The staff address configured on the test host.</summary>
    private const string AdminEmail = "ops@example.test";

    /// <summary>The alert sends one staff mail naming the invoice and the shortfall, and the template row exists.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Shortfall_MailsStaffOnceAndSeedsTheTemplate()
    {
        var sender = new FakeEmailSender();
        var host = EventHandlerTestHost.WithFakeRelay(factory, sender, adminEmail: AdminEmail);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        await PublishAndWaitAsync(
            host,
            new GatewayReversalSurplusShortfallEvent(828282, 7, "bank-gateway", "USD", 1m, 3m) { OccurredAt = TestMoments.Seeded });

        var mail = sender.Sent.Should().ContainSingle(m => m.To == AdminEmail).Which;
        mail.Subject.Should().Contain("#828282");
        mail.Body.Should().Contain("bank-gateway").And.Contain("USD");
        (await context.EmailTemplates.AsNoTracking()
                .AnyAsync(t => t.Slug == StaffAlertTemplatesSeeder.GatewayReversalSurplusShortfallSlug))
            .Should().BeTrue();
    }

    /// <summary>With neither address configured nothing is sent (the handler logs an error naming the setting instead).</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Shortfall_WithNoAddress_SendsNothing()
    {
        var sender = new FakeEmailSender();
        var host = EventHandlerTestHost.WithFakeRelay(factory, sender);

        await PublishAndWaitAsync(
            host, new GatewayReversalSurplusShortfallEvent(1, 1, "bank-gateway", "USD", 0m, 2m) { OccurredAt = TestMoments.Seeded });

        sender.Sent.Should().BeEmpty();
    }

    /// <summary>Every language of the seeded template prints the values of the model the handler sends.</summary>
    /// <param name="language">The language under test.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("de")]
    [InlineData("es")]
    public async Task SeededTemplate_InEveryLanguage_PrintsTheModelAsync(string language)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await StaffAlertTemplatesSeeder.EnsureSeededAsync(context, CancellationToken.None);
        var renderer = new TemplateRenderer(new FakeEmailBrandingProvider());
        var template = await context.EmailTemplates.AsNoTracking()
            .FirstAsync(
                t => t.Slug == StaffAlertTemplatesSeeder.GatewayReversalSurplusShortfallSlug && t.Language == language,
                CancellationToken.None);
        var model = new GatewayReversalSurplusShortfallAdminTemplateModel(
            new InvoiceRefTemplateData(626262), new ClientRefTemplateData(780078), "bank-gateway", "USD", 1.25m, 3.75m);

        var rendered = $"{await renderer.RenderTextAsync(template.Subject, model, CancellationToken.None)}\n"
            + await renderer.RenderHtmlAsync(template.Body, model, CancellationToken.None);

        rendered.Should().Contain("626262").And.Contain("780078").And.Contain("bank-gateway")
            .And.Contain("1.25").And.Contain("3.75").And.Contain("USD");
        rendered.Should().NotContain("{{").And.NotContain("{%");
    }

    /// <summary>Publishes the event on the host's bus and waits until the bus has handled it and everything it sent.</summary>
    /// <param name="host">The host the handler runs in.</param>
    /// <param name="evt">The event to publish.</param>
    /// <returns>A task that completes once the handling, including the staff mail, is done.</returns>
    private static async Task PublishAndWaitAsync(WebApplicationFactory<Program> host, GatewayReversalSurplusShortfallEvent evt)
    {
        await host.Services.GetRequiredService<IHost>().TrackActivity()
            .Timeout(TimeSpan.FromSeconds(60))
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(bus => bus.PublishAsync(evt).AsTask()));
    }
}
