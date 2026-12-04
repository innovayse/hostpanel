using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// Tests for <c>PendingGatewayRefundAdminHandler</c>: a paid-out gateway refund the invoice refused, and a gateway refund
/// pending for an unusual time, each mail the configured staff address, seeding the template on first use.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PendingGatewayRefundAdminHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The staff address configured on the test host.</summary>
    private const string AdminEmail = "ops@example.test";

    /// <summary>A refund that needs attention sends one staff mail naming the invoice, the gateway and the reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NeedsAttention_MailsStaffOnceAndSeedsTheTemplate()
    {
        var sender = new FakeEmailSender();
        var host = EventHandlerTestHost.WithFakeRelay(factory, sender, adminEmail: AdminEmail);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        await bus.PublishAsync(new PendingGatewayRefundNeedsAttentionEvent(
            9, 616161, 10m, "bank-gateway", "Only Paid or PartiallyRefunded invoices can be refunded.") { OccurredAt = TestMoments.Seeded });

        var mail = await WaitForMailAsync(sender);
        mail.Subject.Should().Contain("#616161");
        mail.Body.Should().Contain("bank-gateway").And.Contain("Only Paid or PartiallyRefunded");
        (await context.EmailTemplates.AsNoTracking()
                .AnyAsync(t => t.Slug == StaffAlertTemplatesSeeder.PendingGatewayRefundAttentionSlug))
            .Should().BeTrue();
    }

    /// <summary>An overdue refund sends one staff mail naming the invoice and the hours it has been pending.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Overdue_MailsStaffOnce()
    {
        var sender = new FakeEmailSender();
        var host = EventHandlerTestHost.WithFakeRelay(factory, sender, adminEmail: AdminEmail);
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        await bus.PublishAsync(new PendingGatewayRefundOverdueEvent(9, 626262, 10m, "bank-gateway", 75) { OccurredAt = TestMoments.Seeded });

        var mail = await WaitForMailAsync(sender);
        mail.Subject.Should().Contain("#626262");
        mail.Body.Should().Contain("bank-gateway").And.Contain("75");
    }

    /// <summary>With neither address configured nothing is sent (the handler logs an error naming the setting instead).</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NeedsAttention_WithNoAddress_SendsNothing()
    {
        var sender = new FakeEmailSender();
        var host = EventHandlerTestHost.WithFakeRelay(factory, sender);
        using var scope = host.Services.CreateScope();

        await scope.ServiceProvider.PublishAndWaitAsync(new PendingGatewayRefundNeedsAttentionEvent(
            1, 1, 10m, "bank-gateway", "refused") { OccurredAt = TestMoments.Seeded });

        sender.Sent.Should().BeEmpty();
    }

    /// <summary>Waits for the one staff mail the handler sends.</summary>
    /// <param name="sender">The fake relay.</param>
    /// <returns>The mail.</returns>
    private static async Task<EmailMessage> WaitForMailAsync(FakeEmailSender sender)
    {
        for (var i = 0; i < 50 && !sender.Sent.Any(m => m.To == AdminEmail); i++)
        {
            await Task.Delay(200);
        }

        return sender.Sent.Should().ContainSingle(m => m.To == AdminEmail).Which;
    }
}
