using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.Tracking;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// Tests for <c>InvoicePaymentReversedHandler</c>: when the host reversed a gateway payment and reopened the invoice the
/// client is mailed the invoice link and what is owed again; when only staff were told the client gets nothing.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class InvoicePaymentReversedHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A reopened invoice mails the client once, with the amount due and the invoice link, and seeds every language.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InvoiceReopened_MailsTheClientTheInvoiceLink()
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host,
            new GatewayPaymentReversedEvent(invoiceId, clientId, "test-gateway") { OccurredAt = TestMoments.Seeded, InvoiceReopened = true });

        var message = ReversalMails(emailSender, email, invoiceId).Should().ContainSingle().Subject;
        message.Subject.Should().Contain($"#{invoiceId}");
        message.Body.Should().Contain("10.05").And.Contain("USD");

        using var scope = scenario.Host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var languages = await context.EmailTemplates.AsNoTracking()
            .Where(t => t.Slug == InvoicePaymentReversedTemplatesSeeder.Slug)
            .Select(t => t.Language)
            .ToListAsync();
        languages.Should().BeEquivalentTo(["en", "ru", "hy", "de", "es"]);
    }

    /// <summary>A reversal the host could not record changed nothing on the invoice, so the client is not mailed.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InvoiceNotReopened_MailsTheClientNothing()
    {
        var emailSender = new FakeEmailSender();
        using var scenario = new StoredCredentialScenario(factory, emailSender);
        var (clientId, email) = await scenario.SeedMailableClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, 10.05m);

        await PublishAndWaitAsync(
            scenario.Host,
            new GatewayPaymentReversedEvent(invoiceId, clientId, "test-gateway") { OccurredAt = TestMoments.Seeded });

        ReversalMails(emailSender, email, invoiceId).Should().BeEmpty();
    }

    /// <summary>
    /// The mails to the client that carry the invoice page link. The welcome and invoice-created mails go to the same address
    /// but do not link the invoice page.
    /// </summary>
    /// <param name="emailSender">The fake relay that recorded every mail.</param>
    /// <param name="email">The client's address.</param>
    /// <param name="invoiceId">The reopened invoice.</param>
    /// <returns>The reversal mails sent to the client.</returns>
    private static IReadOnlyList<EmailMessage> ReversalMails(FakeEmailSender emailSender, string email, int invoiceId)
    {
        return emailSender.Sent
            .Where(m => m.To == email && m.Body.Contains($"/client/invoices/{invoiceId}"))
            .ToList();
    }

    /// <summary>Publishes the event on the host's bus and waits until the bus has handled it and everything it sent.</summary>
    /// <param name="host">The host the handler runs in.</param>
    /// <param name="evt">The event to publish.</param>
    /// <returns>A task that completes once the handling, including the mail, is done.</returns>
    private static async Task PublishAndWaitAsync(WebApplicationFactory<Program> host, GatewayPaymentReversedEvent evt)
    {
        await host.Services.GetRequiredService<IHost>().TrackActivity()
            .Timeout(TimeSpan.FromSeconds(60))
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(bus => bus.PublishAsync(evt).AsTask()));
    }
}
