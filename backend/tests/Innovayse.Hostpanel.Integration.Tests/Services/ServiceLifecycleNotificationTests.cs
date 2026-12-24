using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Commands.LiftDomainExpirySuspension;
using Innovayse.Hostpanel.Application.Services.Commands.SuspendService;
using Innovayse.Hostpanel.Application.Services.Commands.TerminateService;
using Innovayse.Hostpanel.Application.Services.Commands.TerminateService.Enums;
using Innovayse.Hostpanel.Application.Services.Commands.UnsuspendService;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// Suspending, unsuspending and terminating a service each write one activity log line and mail the client one email, only when
/// the action succeeds; a refused action writes and sends nothing, a client with no address is not mailed, and a free trial that
/// ends gets its own trial-ended mail instead of the terminated one.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ServiceLifecycleNotificationTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A suspension writes one log line naming the service and the cause, and mails the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_LogsOneLineAndMailsTheClientOnceAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId, SuspensionSource.Overdue, "Unpaid invoice"));

        result.IsSuccess.Should().BeTrue();
        var lines = await LinesAsync(host, clientId, "Suspended Service");
        lines.Should().ContainSingle().Which.Should().Contain($"Service ID: {serviceId}").And.Contain("overdue invoice");
        sender.Sent.Skip(before).Should().ContainSingle(m => m.Subject.Contains("was suspended")).Which.To.Should().Be(email);
    }

    /// <summary>A suspension of a service that is not active is refused, with no log line and no mail.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_OfAServiceThatIsNotActive_LogsAndMailsNothingAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, _) = await SeedAsync(host, new TrialSeed(Activate: false));
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId));

        result.IsFailure.Should().BeTrue();
        (await LinesAsync(host, clientId, "Suspended Service")).Should().BeEmpty();
        sender.Sent.Skip(before).Should().BeEmpty();
    }

    /// <summary>Unsuspending writes one log line and mails the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Unsuspend_LogsOneLineAndMailsTheClientOnceAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        (await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId))).IsSuccess.Should().BeTrue();
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new UnsuspendServiceCommand(serviceId));

        result.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Unsuspended Service")).Should().ContainSingle().Which.Should().Contain($"Service ID: {serviceId}");
        sender.Sent.Skip(before).Should().ContainSingle(m => m.Subject.Contains("is active again")).Which.To.Should().Be(email);
    }

    /// <summary>Unsuspending a service that is not suspended is refused, with no log line and no mail.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Unsuspend_OfAnActiveService_LogsAndMailsNothingAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, _) = await SeedAsync(host, new TrialSeed());
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new UnsuspendServiceCommand(serviceId));

        result.IsFailure.Should().BeTrue();
        (await LinesAsync(host, clientId, "Unsuspended Service")).Should().BeEmpty();
        sender.Sent.Skip(before).Should().BeEmpty();
    }

    /// <summary>A termination of an ordinary service writes one log line and mails the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Terminate_LogsOneLineAndMailsTheClientOnceAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        await EndTrialAsync(host, serviceId);
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new TerminateServiceCommand(serviceId, null, TerminationSource.Manual));

        result.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Terminated Service")).Should().ContainSingle().Which.Should().Contain($"Service ID: {serviceId}");
        sender.Sent.Skip(before).Should().ContainSingle(m => m.Subject.Contains("was terminated")).Which.To.Should().Be(email);
    }

    /// <summary>A free trial that is terminated gets the trial-ended mail only, and one log line.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Terminate_OfARunningTrial_SendsTheTrialEndedMailOnlyAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, _) = await SeedAsync(host, new TrialSeed());
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new TerminateServiceCommand(serviceId));

        result.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Terminated Service")).Should().ContainSingle();
        sender.Sent.Skip(before).Should().ContainSingle().Which.Subject.Should().Contain("has ended");
    }

    /// <summary>A terminate of an already terminated service is refused, with no second log line and no second mail.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Terminate_OfATerminatedService_LogsAndMailsNothingMoreAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, _) = await SeedAsync(host, new TrialSeed());
        (await SettleAsync(host, serviceId, new TerminateServiceCommand(serviceId))).IsSuccess.Should().BeTrue();
        var before = sender.Sent.Count;

        var result = await SettleAsync(host, serviceId, new TerminateServiceCommand(serviceId));

        result.IsFailure.Should().BeTrue();
        (await LinesAsync(host, clientId, "Terminated Service")).Should().ContainSingle();
        sender.Sent.Should().HaveCount(before);
    }

    /// <summary>A client whose sign-in account is gone has no address, so the suspension is logged but nothing is mailed.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_OfAClientWithNoAddress_LogsButMailsNothingAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        using (var scope = host.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            (await users.DeleteAsync((await users.FindByEmailAsync(email))!)).Succeeded.Should().BeTrue();
        }

        var before = sender.Sent.Count;
        var result = await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId));

        result.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Suspended Service")).Should().ContainSingle();
        sender.Sent.Skip(before).Should().BeEmpty();
    }

    /// <summary>
    /// A contact who switched "Product Emails" off gets no copy of the suspension mail while one who left it on does; the
    /// suspension is logged either way.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Suspend_HonoursTheContactsProductEmailsSwitchAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        var optedIn = $"in-{Guid.NewGuid():N}@example.test";
        var optedOut = $"out-{Guid.NewGuid():N}@example.test";
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var client = await context.Clients.Include(c => c.Contacts).FirstAsync(c => c.Id == clientId, CancellationToken.None);
            var address = new PostalAddress(null, null, null, null, null, null);
            client.AddContact(new ContactDetails(
                "Grace", "Hopper", null, optedIn, null, ContactType.Billing, address, new ContactNotifications(true, true, true, true, true, true)));
            client.AddContact(new ContactDetails(
                "Alan", "Turing", null, optedOut, null, ContactType.Billing, address, new ContactNotifications(true, true, true, false, true, true)));
            await context.SaveChangesAsync(CancellationToken.None);
        }

        var before = sender.Sent.Count;
        var result = await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId));

        result.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Suspended Service")).Should().ContainSingle();
        var recipients = sender.Sent.Skip(before).Select(m => m.To).ToList();
        recipients.Should().Contain(email).And.Contain(optedIn).And.NotContain(optedOut);
    }

    /// <summary>A domain expiry suspension and its lift by the renewal each log one line and mail the client once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DomainExpirySuspendAndLift_LogAndMailOnceEachAsync()
    {
        var sender = new FakeEmailSender();
        using var host = TrialTestSeeds.LiveHost(factory, sender);
        var (clientId, serviceId, email) = await SeedAsync(host, new TrialSeed());
        var before = sender.Sent.Count;

        var suspended = await SettleAsync(host, serviceId, new SuspendServiceCommand(serviceId, SuspensionSource.DomainExpired));

        suspended.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Suspended Service")).Should().ContainSingle().Which.Should().Contain("domain expiry");
        sender.Sent.Skip(before).Should().ContainSingle(m => m.Subject.Contains("was suspended")).Which.To.Should().Be(email);
        before = sender.Sent.Count;

        var lifted = await SettleAsync(host, serviceId, new LiftDomainExpirySuspensionCommand(serviceId));

        lifted.IsSuccess.Should().BeTrue();
        (await LinesAsync(host, clientId, "Unsuspended Service")).Should().ContainSingle().Which.Should().Contain("domain expiry");
        sender.Sent.Skip(before).Should().ContainSingle(m => m.Subject.Contains("is active again")).Which.To.Should().Be(email);
    }

    /// <summary>Seeds a running trial on the host and waits until the seeding's own events are handled.</summary>
    /// <param name="host">The host to seed through.</param>
    /// <param name="seed">The trial rules and the state of the service.</param>
    /// <returns>The client id, the service id and the client's email address.</returns>
    private static Task<(int ClientId, int ServiceId, string Email)> SeedAsync(ClockedHost host, TrialSeed seed) =>
        TrialTestSeeds.SettleAsync(host.Services, () => TrialTestSeeds.SeedTrialAsync(host.Services, seed));

    /// <summary>Sends one command on a fresh scope's bus and waits until every message it set off was handled.</summary>
    /// <param name="host">The host to dispatch on.</param>
    /// <param name="serviceId">The service, unused but kept for readable call sites.</param>
    /// <param name="command">The command to send.</param>
    /// <returns>The command's result.</returns>
    private static Task<Result> SettleAsync(ClockedHost host, int serviceId, object command) =>
        TrialTestSeeds.SettleAsync(
            host.Services,
            async () =>
            {
                using var scope = host.Services.CreateScope();
                var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
                return await bus.InvokeAsync<Result>(command, CancellationToken.None);
            });

    /// <summary>Takes the service out of its free trial, so a termination is an ordinary one.</summary>
    /// <param name="host">The host to write through.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>A task that completes once the trial status is cleared.</returns>
    private static async Task EndTrialAsync(ClockedHost host, int serviceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await context.ClientServices.Where(s => s.Id == serviceId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.TrialStatus, (TrialStatus?)null), CancellationToken.None);
    }

    /// <summary>Reads the client's activity log lines that start with a text.</summary>
    /// <param name="host">The host to read through.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="prefix">What the line starts with.</param>
    /// <returns>The descriptions.</returns>
    private static async Task<List<string>> LinesAsync(ClockedHost host, int clientId, string prefix)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == clientId && l.Description.StartsWith(prefix))
            .Select(l => l.Description)
            .ToListAsync(CancellationToken.None);
    }
}
