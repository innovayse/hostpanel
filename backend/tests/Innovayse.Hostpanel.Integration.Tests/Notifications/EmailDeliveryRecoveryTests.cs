using System.Collections.Concurrent;
using System.Net;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Commands.SendEmail;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// Integration tests for recovering from a failed outgoing email: the admin resend endpoint, the staff alert on a permanent
/// refusal, the retry of a transient one, and the startup rules for the notification addresses.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class EmailDeliveryRecoveryTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The staff mailbox the alerts go to.</summary>
    private const string StaffAddress = "staff-recovery@example.test";

    /// <summary>The typed data every send uses.</summary>
    private static readonly UserInviteTemplateModel AdaInvite = new("https://panel.example/invite", "Acme Ltd", "Ada");

    /// <summary>A resend of a failed entry mails the recipient again and writes a new, successful log row.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resend_FailedEntry_SendsAgainAndLogsANewSuccess()
    {
        var relay = new SelectiveSender();
        var host = HostWith(relay);
        var to = $"resend-{Guid.NewGuid():N}@example.test";
        var failedId = await SeedLogAsync(host, to, EmailSendFailure.RecipientRejected);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var response = await admin.PostAsync($"/api/admin/email-logs/{failedId}/resend", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        relay.Sent.Should().ContainSingle(m => m.To == to);
        var rows = await LogsForAsync(host, to);
        rows.Should().HaveCount(2);
        rows.Single(l => l.Id == failedId).Success.Should().BeFalse("the failed row stays as history");
        rows.Single(l => l.Id != failedId).Success.Should().BeTrue();
    }

    /// <summary>A delivered entry is refused with 409, so the recipient is never mailed twice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resend_DeliveredEntry_Refuses409()
    {
        var relay = new SelectiveSender();
        var host = HostWith(relay);
        var to = $"resend-ok-{Guid.NewGuid():N}@example.test";
        var deliveredId = await SeedLogAsync(host, to, null);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var response = await admin.PostAsync($"/api/admin/email-logs/{deliveredId}/resend", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        relay.Sent.Should().BeEmpty();
    }

    /// <summary>An id naming no entry answers 404.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resend_UnknownEntry_Refuses404()
    {
        var host = HostWith(new SelectiveSender());
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var response = await admin.PostAsync("/api/admin/email-logs/2000000000/resend", null);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>A permanent refusal (unknown mailbox) alerts staff exactly once and is not retried.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Send_PermanentRefusal_AlertsStaffOnce()
    {
        var bad = $"nobody-{Guid.NewGuid():N}@example.test";
        var relay = new SelectiveSender { Refuse = a => a == bad ? EmailSendFailure.RecipientRejected : null };
        var host = HostWith(relay);
        var slug = $"recovery-{Guid.NewGuid():N}";
        await NotificationsTestSeeds.EnsureTemplateAsync(factory, slug, "Hello {{first_name}}");

        var outcome = await InvokeAsync(host, new SendEmailCommand(bad, null, slug, AdaInvite));

        outcome.IsSuccess.Should().BeTrue();
        relay.Attempts.Count(a => a == bad).Should().Be(1, "a permanent refusal is not retried");
        relay.Sent.Count(m => m.To == StaffAddress).Should().Be(1);
    }

    /// <summary>When the alert mail is refused as well, no further alert follows, so there is no loop.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Send_AlertItselfRefused_DoesNotAlertAgain()
    {
        var bad = $"nobody-{Guid.NewGuid():N}@example.test";
        var relay = new SelectiveSender
        {
            Refuse = a => a == bad || a == StaffAddress ? EmailSendFailure.RecipientRejected : null,
        };
        var host = HostWith(relay);
        var slug = $"recovery-{Guid.NewGuid():N}";
        await NotificationsTestSeeds.EnsureTemplateAsync(factory, slug, "Hello {{first_name}}");

        var outcome = await InvokeAsync(host, new SendEmailCommand(bad, null, slug, AdaInvite));

        outcome.IsSuccess.Should().BeTrue();
        relay.Attempts.Count(a => a == StaffAddress).Should().Be(1);
    }

    /// <summary>A transient failure of a keyed send is logged as failed, raises the retry, and sends no staff alert.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Send_TransientFailure_IsRetriedNotAlerted()
    {
        var relay = new SelectiveSender { Refuse = _ => EmailSendFailure.RelayUnreachable };
        var host = HostWith(relay);
        var slug = $"recovery-{Guid.NewGuid():N}";
        await NotificationsTestSeeds.EnsureTemplateAsync(factory, slug, "Hello {{first_name}}");
        var to = $"transient-{Guid.NewGuid():N}@example.test";
        var command = new SendEmailCommand(to, null, slug, AdaInvite, IdempotencyKey: EmailIdempotencyKey.ForParts(slug, to));

        var thrown = await Record.ExceptionAsync(() => InvokeAsync(host, command));

        thrown.Should().NotBeNull("a transient failure surfaces so Wolverine retries the delivery");
        relay.Attempts.Should().NotContain(StaffAddress);
        (await LogsForAsync(host, to)).Should().ContainSingle().Which.Success.Should().BeFalse();
    }

    /// <summary>A malformed support or admin address is refused at startup; empty and valid ones pass.</summary>
    /// <param name="admin">The configured admin address.</param>
    /// <param name="contact">The configured contact address.</param>
    /// <param name="valid">Whether the rules accept the pair.</param>
    [Theory]
    [InlineData(null, null, true)]
    [InlineData("", "  ", true)]
    [InlineData("ops@example.test", "support@example.test", true)]
    [InlineData("not-an-address", null, false)]
    [InlineData(null, "support@localhost", false)]
    [InlineData(" support@example.test", null, false)]
    [InlineData("Support <support@example.test>", null, false)]
    public void AddressRules_AcceptOnlyEmptyOrPlainAddresses(string? admin, string? contact, bool valid)
    {
        var options = new NotificationOptions { AdminEmail = admin!, ContactEmail = contact! };

        NotificationAddressRules.IsValid(options).Should().Be(valid);
    }

    /// <summary>Builds a host with the staff address set and the recording relay in place.</summary>
    /// <param name="relay">The relay the host mails through.</param>
    /// <returns>The isolated host.</returns>
    private WebApplicationFactory<Program> HostWith(SelectiveSender relay) =>
        EventHandlerTestHost.WithFakeRelay(factory, relay, adminEmail: StaffAddress);

    /// <summary>Stores one log row, failed with <paramref name="failure"/> or delivered when it is null.</summary>
    /// <param name="host">The host whose database to write.</param>
    /// <param name="to">The recipient address.</param>
    /// <param name="failure">The failure reason, or null for a delivered mail.</param>
    /// <returns>The id of the new row.</returns>
    private static async Task<int> SeedLogAsync(WebApplicationFactory<Program> host, string to, EmailSendFailure? failure)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = EmailLog.Create(to, "Hello Ada", "Body", failure, scope.ServiceProvider.GetRequiredService<IClock>().UtcNow);
        context.EmailLogs.Add(log);
        await context.SaveChangesAsync();
        return log.Id;
    }

    /// <summary>Reads every log row written for one recipient, oldest first.</summary>
    /// <param name="host">The host whose database to read.</param>
    /// <param name="to">The recipient address.</param>
    /// <returns>The rows.</returns>
    private static async Task<List<EmailLog>> LogsForAsync(WebApplicationFactory<Program> host, string to)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.EmailLogs.AsNoTracking().Where(l => l.To == to).OrderBy(l => l.Id).ToListAsync();
    }

    /// <summary>Dispatches a send in a scope of its own, as one delivery would.</summary>
    /// <param name="host">The host whose bus to use.</param>
    /// <param name="command">The command to dispatch.</param>
    /// <returns>The handler's answer.</returns>
    private static async Task<Innovayse.Hostpanel.Shared.Models.Result> InvokeAsync(
        WebApplicationFactory<Program> host, SendEmailCommand command)
    {
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Innovayse.Hostpanel.Shared.Models.Result>(command, CancellationToken.None);
    }

    /// <summary>A relay that refuses chosen recipients and records every attempt and every accepted message.</summary>
    private sealed class SelectiveSender : IEmailSender
    {
        /// <summary>Every recipient the relay was asked to mail, accepted or not.</summary>
        private readonly ConcurrentQueue<string> _attempts = new();

        /// <summary>Every message the relay accepted.</summary>
        private readonly ConcurrentQueue<EmailMessage> _sent = new();

        /// <summary>Gets the recipients the relay was asked to mail.</summary>
        public IReadOnlyList<string> Attempts => _attempts.ToArray();

        /// <summary>Gets the accepted messages.</summary>
        public IReadOnlyList<EmailMessage> Sent => _sent.ToArray();

        /// <summary>Gets or sets the rule that names the refusal for a recipient, or null to accept it.</summary>
        public Func<string, EmailSendFailure?> Refuse { get; init; } = _ => null;

        /// <inheritdoc/>
        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct)
        {
            _attempts.Enqueue(message.To);
            if (Refuse(message.To) is { } failure)
            {
                return Task.FromResult(EmailSendResult.Failed(failure));
            }

            _sent.Enqueue(message);
            return Task.FromResult(EmailSendResult.Sent);
        }
    }
}
