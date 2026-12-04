using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.Tracking;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// Tests for <c>PendingGatewayRefundNotificationHandler</c>: the invoice's client is mailed when a gateway refund is
/// started (with the amount and a safe claim link), when it is paid out and when it ends without a payout, and every
/// language of the three templates is seeded.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PendingGatewayRefundNotificationHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A started refund mails the client the amount and the claim link, and seeds every language of the three templates.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Created_MailsTheAmountAndTheClaimLink()
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host,
            new PendingGatewayRefundCreatedEvent(501, invoiceId, 4.25m, "https://pay.example.com/claim/abc") { OccurredAt = TestMoments.Seeded });

        var message = RefundMails(emailSender, email, invoiceId).Should().ContainSingle().Subject;
        message.Body.Should().Contain("4.25").And.Contain("USD").And.Contain("https://pay.example.com/claim/abc");

        using var scope = scenario.Host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        foreach (var slug in new[]
        {
            PendingGatewayRefundTemplatesSeeder.CreatedSlug,
            PendingGatewayRefundTemplatesSeeder.CompletedSlug,
            PendingGatewayRefundTemplatesSeeder.FailedSlug,
        })
        {
            var languages = await context.EmailTemplates.AsNoTracking().Where(t => t.Slug == slug).Select(t => t.Language).ToListAsync();
            languages.Should().BeEquivalentTo(["en", "ru", "hy", "de", "es"]);
        }
    }

    /// <summary>A link that is not a plain https link is never put in the mail.</summary>
    /// <param name="claimUrl">The link the event carries.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("http://pay.example.com/claim/abc")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@pay.example.com/claim/abc")]
    [InlineData("not a link")]
    [InlineData(null)]
    public async Task Created_UnsafeClaimLink_IsLeftOut(string? claimUrl)
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host,
            new PendingGatewayRefundCreatedEvent(502, invoiceId, 4.25m, claimUrl) { OccurredAt = TestMoments.Seeded });

        var message = RefundMails(emailSender, email, invoiceId).Should().ContainSingle().Subject;
        message.Body.Should().Contain("4.25");
        message.Body.Should().NotContain("javascript:").And.NotContain("user:pass").And.NotContain("claim/abc");
    }

    /// <summary>A paid-out refund mails the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Completed_MailsTheClient()
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host, new PendingGatewayRefundCompletedEvent(503, invoiceId, 4.25m) { OccurredAt = TestMoments.Seeded });

        var message = RefundMails(emailSender, email, invoiceId).Should().ContainSingle().Subject;
        message.Body.Should().Contain("4.25").And.Contain("USD");
    }

    /// <summary>A refund that ended without a payout mails the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Failed_MailsTheClient()
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host, new PendingGatewayRefundFailedEvent(504, invoiceId, 4.25m) { OccurredAt = TestMoments.Seeded });

        var message = RefundMails(emailSender, email, invoiceId).Should().ContainSingle().Subject;
        message.Body.Should().Contain("4.25").And.Contain("USD");
    }

    /// <summary>
    /// The mails to the client that carry the invoice page link. The welcome and invoice-created mails go to the same address
    /// but do not link the invoice page.
    /// </summary>
    /// <param name="emailSender">The fake relay that recorded every mail.</param>
    /// <param name="email">The client's address.</param>
    /// <param name="invoiceId">The invoice the refund is for.</param>
    /// <returns>The refund mails sent to the client.</returns>
    private static IReadOnlyList<EmailMessage> RefundMails(FakeEmailSender emailSender, string email, int invoiceId)
    {
        return emailSender.Sent
            .Where(m => m.To == email && m.Body.Contains($"/client/invoices/{invoiceId}"))
            .ToList();
    }

    /// <summary>Publishes the event on the host's bus and waits until the bus has handled it and everything it sent.</summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="host">The host the handler runs in.</param>
    /// <param name="evt">The event to publish.</param>
    /// <returns>A task that completes once the handling, including the mail, is done.</returns>
    private static async Task PublishAndWaitAsync<TEvent>(WebApplicationFactory<Program> host, TEvent evt)
        where TEvent : IDomainEvent
    {
        await host.Services.GetRequiredService<IHost>().TrackActivity()
            .Timeout(TimeSpan.FromSeconds(60))
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(bus => bus.PublishAsync(evt).AsTask()));
    }
}
