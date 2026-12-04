using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.RetryNotificationDelivery;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.SetMyNotificationConsent;
using Innovayse.Hostpanel.Application.Notifications.Channels.Events;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Clients.Events;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Domain.Services.Events;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// The client side of the notification channels against PostgreSQL: the outbox writes a client row only with consent, the
/// dispatcher asks for consent and the address again before each attempt, the consent and retry commands, the
/// withdrawal on an address change, and the provisioning failure told to staff once per service and code. Every test uses
/// its own channel id, so rows other tests write are never counted.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ClientNotificationChannelTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A phone number in international form.</summary>
    private const string Phone = "+37455123456";

    /// <summary>Another phone number in international form, the one the client changes to.</summary>
    private const string OtherPhone = "+37455654321";

    /// <summary>The outbox writes one client row per consented channel, keeps the client and kind only, and never twice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Outbox_ClientNotice_WritesOneRowOnlyWithConsent()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        var notice = new ClientChannelNotice(NotificationEventKinds.InvoicePaid, Guid.NewGuid().ToString("N"), clientId, ["42"], "42", TestMoments.Seeded);

        await EnqueueAsync(notice);
        (await RowsAsync(plugin)).Should().BeEmpty("no row is written before the client opts in");

        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await EnqueueAsync(notice);
        await EnqueueAsync(notice);

        var row = (await RowsAsync(plugin)).Should().ContainSingle().Subject;
        row.Audience.Should().Be(NotificationDeliveryAudience.Client);
        row.ClientId.Should().Be(clientId);
        row.AddressKind.Should().Be(NotificationAddressKind.Phone);
        row.AdminPath.Should().BeNull();
        row.Text.Should().NotContain(Phone);
    }

    /// <summary>A consented client with a valid number gets the message, addressed to the number read at send time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Dispatcher_ClientRow_DeliversToTheCurrentAddress()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await SeedClientRowAsync(plugin, clientId);
        var channel = new RecordingChannel();

        await RunDispatcherAsync(plugin, channel);

        var message = channel.Sent.Should().ContainSingle().Subject;
        message.Audience.Should().Be(NotificationAudience.Client);
        message.Recipient.Should().Be(NotificationRecipient.Create(NotificationRecipientKind.Phone, Phone));
        (await RowsAsync(plugin)).Should().ContainSingle().Which.Status.Should().Be(NotificationDeliveryStatus.Delivered);
    }

    /// <summary>An opt-out after the row was queued stops it: the dispatcher re-reads consent and skips without calling the channel.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Dispatcher_OptOutAfterQueueing_SkipsWithoutSending()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await SeedClientRowAsync(plugin, clientId);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: false);
        var channel = new RecordingChannel();

        await RunDispatcherAsync(plugin, channel);

        channel.Sent.Should().BeEmpty();
        var row = (await RowsAsync(plugin)).Should().ContainSingle().Subject;
        row.Status.Should().Be(NotificationDeliveryStatus.Skipped);
        row.LastErrorCode.Should().Be(ClientNotificationRecipients.NoConsent);
    }

    /// <summary>A consented client whose number was removed afterwards is skipped without calling the channel.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Dispatcher_MissingAddress_SkipsWithoutSending()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await SeedClientRowAsync(plugin, clientId);
        await ChangePhoneWithoutEventAsync(clientId, phone: null);
        var channel = new RecordingChannel();

        await RunDispatcherAsync(plugin, channel);

        channel.Sent.Should().BeEmpty();
        var row = (await RowsAsync(plugin)).Should().ContainSingle().Subject;
        row.Status.Should().Be(NotificationDeliveryStatus.Skipped);
        row.LastErrorCode.Should().Be(ClientNotificationRecipients.NoAddress);
    }

    /// <summary>
    /// A number changed after the client agreed is never messaged, even before the change event is handled: the dispatcher
    /// compares the fingerprint of the current number with the one the consent was given for. The number is changed
    /// without raising the event, as if the handler had not run yet, and the stored consent is still granted.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Dispatcher_AddressChangedBeforeTheEventIsHandled_SkipsWithoutSending()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await SeedClientRowAsync(plugin, clientId);
        await ChangePhoneWithoutEventAsync(clientId, OtherPhone);
        var channel = new RecordingChannel();

        await RunDispatcherAsync(plugin, channel);

        channel.Sent.Should().BeEmpty("consent to the old number is not consent to the new one");
        var row = (await RowsAsync(plugin)).Should().ContainSingle().Subject;
        row.Status.Should().Be(NotificationDeliveryStatus.Skipped);
        row.LastErrorCode.Should().Be(ClientNotificationRecipients.AddressChanged);
        (await ConsentsAsync(clientId)).Single(c => c.AddressKind == NotificationAddressKind.Phone).IsGranted
            .Should().BeTrue("the withdrawal has not been handled, and sending did not depend on it");
    }

    /// <summary>An opt-in keeps the fingerprint of the number the client has while answering, never the number itself.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetConsent_OptIn_KeepsTheFingerprintOfTheCurrentAddress()
    {
        var clientId = await SeedClientAsync(Phone);

        (await SetConsentAsync(clientId, granted: true)).IsSuccess.Should().BeTrue();

        var consent = (await ConsentsAsync(clientId)).Single(c => c.AddressKind == NotificationAddressKind.Phone);
        consent.AddressFingerprint.Should().Be(Fingerprint(NotificationAddressKind.Phone, Phone));
        consent.AddressFingerprint.Should().NotContain(Phone.TrimStart('+'));
    }

    /// <summary>
    /// An opt-in while the client has no number is refused with its own code and stores nothing: a consent covering no
    /// address would show as on while nothing could ever be sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetConsent_OptInWithoutAnAddress_IsRefused()
    {
        var clientId = await SeedClientAsync(phone: null);

        var result = await SetConsentAsync(clientId, granted: true);

        result.IsFailure.Should().BeTrue();
        result.ErrorCode.Should().Be(HostpanelErrorCodes.NOTIFICATION_CONSENT_ADDRESS_MISSING);
        (await ConsentsAsync(clientId)).Should().NotContain(c => c.AddressKind == NotificationAddressKind.Phone);
        (await SetConsentAsync(clientId, granted: false)).IsSuccess.Should().BeTrue("an opt-out never needs an address");
    }

    /// <summary>
    /// A granted e-mail consent stored without a fingerprint (written before opt-ins needed an address) covers nothing, so
    /// a sign-in does not treat every asserted address as a change of it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignOn_GrantedConsentWithoutFingerprint_RecordsNothing()
    {
        var subject = $"consent-{Guid.NewGuid():N}";
        var clientId = await SeedClientAsync(Phone, subject);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.ClientNotificationConsents.Add(ClientNotificationConsent.Create(
                clientId, NotificationAddressKind.Email, true, TestMoments.Seeded, Fingerprint(NotificationAddressKind.Email, "ada@example.test")));
            await db.SaveChangesAsync();
            await db.ClientNotificationConsents
                .Where(c => c.ClientId == clientId && c.AddressKind == NotificationAddressKind.Email)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.AddressFingerprint, (string?)null));
        }

        (await DetectSignOnEmailAsync(subject, "ada.new@example.test")).Should().BeFalse();
        (await ActivityAsync(clientId, "the address changed")).Should().BeEmpty();
    }

    /// <summary>
    /// A client who opted in again for the new number before the change event arrived keeps that consent: the late event
    /// finds a consent covering the current number and leaves it alone.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PhoneChanged_EventArrivingAfterAnOptInForTheNewNumber_KeepsTheConsent()
    {
        var clientId = await SeedClientAsync(Phone);
        await SetConsentAsync(clientId, granted: true);
        await ChangePhoneWithoutEventAsync(clientId, OtherPhone);
        await SetConsentAsync(clientId, granted: true);

        using (var scope = factory.Services.CreateScope())
        {
            var handler = ActivatorUtilities.CreateInstance<RevokeConsentOnAddressChangeHandler>(scope.ServiceProvider);
            await handler.HandleAsync(new ClientPhoneChangedEvent(clientId, TestMoments.Seeded), CancellationToken.None);
        }

        var phone = (await ConsentsAsync(clientId)).Single(c => c.AddressKind == NotificationAddressKind.Phone);
        phone.IsGranted.Should().BeTrue();
        phone.AddressFingerprint.Should().Be(Fingerprint(NotificationAddressKind.Phone, OtherPhone));
        (await ActivityAsync(clientId, "the address changed")).Should().BeEmpty();
    }

    /// <summary>
    /// A sign-in whose provider asserts another address than the consented one records the e-mail change; the consented
    /// address, in any letter case, records nothing, and neither does a person without a granted e-mail consent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignOn_ChangedEmail_IsRecorded_ConsentedEmailIsNot()
    {
        const string consented = "ada@example.test";
        var subject = $"consent-{Guid.NewGuid():N}";
        var clientId = await SeedClientAsync(Phone, subject);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.ClientNotificationConsents.Add(ClientNotificationConsent.Create(
                clientId, NotificationAddressKind.Email, true, TestMoments.Seeded, Fingerprint(NotificationAddressKind.Email, consented)));
            await db.SaveChangesAsync();
        }

        (await DetectSignOnEmailAsync(subject, consented)).Should().BeFalse();
        (await DetectSignOnEmailAsync(subject, "ADA@example.test")).Should().BeFalse();
        (await DetectSignOnEmailAsync($"unknown-{Guid.NewGuid():N}", "someone@example.test")).Should().BeFalse();
        (await DetectSignOnEmailAsync(subject, "ada.new@example.test")).Should().BeTrue();
    }

    /// <summary>
    /// The sign-in's best-effort detection swallows a failing dependency, so the sign-in goes on, while a cancelled request
    /// still cancels.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignOn_DetectionFailure_DoesNotFailSignIn_CancellationPropagates()
    {
        var subject = $"consent-{Guid.NewGuid():N}";
        var clientId = await SeedClientAsync(Phone, subject);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.ClientNotificationConsents.Add(ClientNotificationConsent.Create(
                clientId, NotificationAddressKind.Email, true, TestMoments.Seeded, Fingerprint(NotificationAddressKind.Email, "ada@example.test")));
            await db.SaveChangesAsync();
        }

        using var detectScope = factory.Services.CreateScope();
        var detector = new SignOnEmailChangeDetector(
            detectScope.ServiceProvider.GetRequiredService<IHostpanelDbContext>(),
            detectScope.ServiceProvider.GetRequiredService<IMessageBus>(),
            new ThrowingFingerprints(),
            NullLogger<SignOnEmailChangeDetector>.Instance);

        var plain = () => detector.DetectAsync(subject, "ada.new@example.test", CancellationToken.None);
        await plain.Should().ThrowAsync<InvalidOperationException>("the dependency fails");
        (await detector.DetectBestEffortAsync(subject, "ada.new@example.test", CancellationToken.None))
            .Should().BeFalse("a failure is logged and the sign-in continues");

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var aborted = () => detector.DetectBestEffortAsync(subject, "ada.new@example.test", cancelled.Token);
        await aborted.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>The first answer creates the consent with its moment and a log line; repeating it changes nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetConsent_FirstAnswerSaved_RepeatChangesNothing()
    {
        var clientId = await SeedClientAsync(Phone);

        var first = await SetConsentAsync(clientId, granted: true);
        var repeat = await SetConsentAsync(clientId, granted: true);

        first.IsSuccess.Should().BeTrue();
        repeat.IsSuccess.Should().BeTrue();
        var phone = repeat.Value!.Single(c => c.AddressKind == NotificationAddressKind.Phone);
        phone.Granted.Should().BeTrue();
        phone.HasAddress.Should().BeTrue();
        phone.GrantedAt.Should().Be(first.Value!.Single(c => c.AddressKind == NotificationAddressKind.Phone).GrantedAt);
        (await ActivityAsync(clientId, "Opted in to")).Should().ContainSingle();
    }

    /// <summary>Two first answers at once both succeed and leave one row: the loser of the unique index applies its answer to the winner's.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetConsent_ConcurrentFirstAnswers_BothSucceedWithOneRow()
    {
        var clientId = await SeedClientAsync(Phone);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => SetConsentAsync(clientId, granted: true)));

        results.Should().OnlyContain(r => r.IsSuccess);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.ClientNotificationConsents.AsNoTracking()
            .Where(c => c.ClientId == clientId && c.AddressKind == NotificationAddressKind.Phone)
            .ToListAsync();
        rows.Should().ContainSingle().Which.IsGranted.Should().BeTrue();
    }

    /// <summary>A changed phone number withdraws a granted phone consent, stamped and marked, and leaves the e-mail consent alone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PhoneChanged_RevokesPhoneConsentOnly()
    {
        var clientId = await SeedClientAsync(Phone);
        await SeedConsentAsync(clientId, NotificationAddressKind.Phone, granted: true);
        await SeedConsentAsync(clientId, NotificationAddressKind.Email, granted: true, "ada@example.test");
        await ChangePhoneWithoutEventAsync(clientId, OtherPhone);

        using (var scope = factory.Services.CreateScope())
        {
            var handler = ActivatorUtilities.CreateInstance<RevokeConsentOnAddressChangeHandler>(scope.ServiceProvider);
            await handler.HandleAsync(new ClientPhoneChangedEvent(clientId, TestMoments.Seeded), CancellationToken.None);
            await handler.HandleAsync(new ClientPhoneChangedEvent(clientId, TestMoments.Seeded), CancellationToken.None);
        }

        var consents = await ConsentsAsync(clientId);
        var phone = consents.Single(c => c.AddressKind == NotificationAddressKind.Phone);
        phone.IsGranted.Should().BeFalse();
        phone.RevokedAt.Should().NotBeNull();
        phone.AddressChangedAt.Should().Be(phone.RevokedAt);
        consents.Single(c => c.AddressKind == NotificationAddressKind.Email).IsGranted.Should().BeTrue();
        (await ActivityAsync(clientId, "the address changed")).Should().ContainSingle("a second handling finds nothing granted");
    }

    /// <summary>Staff retry a failed row: it is queued again with a log line; a row not failed or missing is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Retry_FailedRowRequeued_OthersRefused()
    {
        var plugin = await SeedClientChannelAsync();
        var clientId = await SeedClientAsync(Phone);
        var pendingId = await SeedClientRowAsync(plugin, clientId);
        var failedId = await SeedClientRowAsync(plugin, clientId, failed: true);

        var retried = await RetryAsync(failedId);
        var notFailed = await RetryAsync(pendingId);
        var missing = await RetryAsync(int.MaxValue);

        retried.IsSuccess.Should().BeTrue();
        notFailed.ErrorCode.Should().Be(HostpanelErrorCodes.NOTIFICATION_DELIVERY_RETRY_CONFLICT);
        missing.ErrorCode.Should().Be(HostpanelErrorCodes.NOTIFICATION_DELIVERY_NOT_FOUND);
        (await RowsAsync(plugin)).Single(r => r.Id == failedId).Status.Should().NotBe(NotificationDeliveryStatus.Failed);
        (await ActivityAsync(clientId, $"Retried notification delivery #{failedId} ")).Should().ContainSingle();
    }

    /// <summary>A provisioning failure is told to staff once per service and code, however often the event arrives.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ProvisioningFailed_ToldOncePerServiceAndCode()
    {
        var plugin = $"test-channel-{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.NotificationChannelSubscriptions.Add(
                NotificationChannelSubscription.Create(plugin, "en", [NotificationEventKinds.ServiceProvisioningFailed]));
            await db.SaveChangesAsync();
        }

        var clientId = await SeedClientAsync(phone: null);
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        var failed = new ServiceProvisioningFailedEvent(serviceId, clientId, "NO_ELIGIBLE_SERVER") { OccurredAt = TestMoments.Seeded };
        var otherCode = new ServiceProvisioningFailedEvent(serviceId, clientId, "PANEL_DOMAIN_INVALID") { OccurredAt = TestMoments.Seeded };

        using (var scope = factory.Services.CreateScope())
        {
            var handler = ActivatorUtilities.CreateInstance<NotifyChannelsHandler>(scope.ServiceProvider);
            await handler.HandleAsync(failed, CancellationToken.None);
            await handler.HandleAsync(failed with { OccurredAt = TestMoments.Seeded.AddMinutes(5) }, CancellationToken.None);
            await handler.HandleAsync(otherCode, CancellationToken.None);
        }

        var rows = await RowsAsync(plugin);
        rows.Should().HaveCount(2);
        rows.Should().OnlyContain(r => r.Kind == NotificationEventKinds.ServiceProvisioningFailed && r.Audience == NotificationDeliveryAudience.Staff);
        rows.Select(r => r.EventId).Should().OnlyHaveUniqueItems();
    }

    /// <summary>Seeds a channel subscription that sends invoice-paid messages to clients' phones.</summary>
    /// <returns>The channel's plugin id.</returns>
    private async Task<string> SeedClientChannelAsync()
    {
        var plugin = $"test-channel-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subscription = NotificationChannelSubscription.Create(plugin, "en", []);
        subscription.UpdateClientDelivery(NotificationAddressKind.Phone, [NotificationEventKinds.InvoicePaid]);
        db.NotificationChannelSubscriptions.Add(subscription);
        await db.SaveChangesAsync();
        return plugin;
    }

    /// <summary>Seeds a client.</summary>
    /// <param name="phone">The profile phone number, or <see langword="null"/> for none.</param>
    /// <param name="subject">The owner's subject id, or <see langword="null"/> for a fresh one.</param>
    /// <returns>The client id.</returns>
    private async Task<int> SeedClientAsync(string? phone, string? subject = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var client = Client.Create(subject ?? $"consent-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        client.Update("Ada", "Lovelace", null, phone, TestMoments.Seeded);
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return client.Id;
    }

    /// <summary>Creates or changes a client's consent directly, for the address the client has now.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="kind">The kind of address.</param>
    /// <param name="granted">The answer.</param>
    /// <param name="address">The address agreed for, when the client's address lives outside the client record (the sign-in e-mail
    /// is the identity account's, which a directly seeded client has none of); otherwise it is read from the client.</param>
    /// <returns>A task that completes when the consent is saved.</returns>
    private async Task SeedConsentAsync(int clientId, NotificationAddressKind kind, bool granted, string? address = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var fingerprint = address is null
            ? await scope.ServiceProvider.GetRequiredService<ClientNotificationAddresses>()
                .ReadFingerprintAsync(clientId, kind, CancellationToken.None)
            : Fingerprint(kind, address);
        var consent = await db.ClientNotificationConsents.FirstOrDefaultAsync(c => c.ClientId == clientId && c.AddressKind == kind);
        if (consent is null)
        {
            db.ClientNotificationConsents.Add(ClientNotificationConsent.Create(clientId, kind, granted, TestMoments.Seeded, fingerprint));
        }
        else
        {
            consent.Set(granted, TestMoments.Seeded.AddMinutes(1), fingerprint);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Changes a client's phone number in the database without raising <see cref="ClientPhoneChangedEvent"/>, as if the
    /// event had not been handled yet.
    /// </summary>
    /// <param name="clientId">The client.</param>
    /// <param name="phone">The new number.</param>
    /// <returns>A task that completes when the number is saved.</returns>
    private async Task ChangePhoneWithoutEventAsync(int clientId, string? phone)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Clients.Where(c => c.Id == clientId).ExecuteUpdateAsync(s => s.SetProperty(c => c.Phone, phone));
    }

    /// <summary>The deployment's fingerprint of an address.</summary>
    /// <param name="kind">The kind of address.</param>
    /// <param name="address">The address.</param>
    /// <returns>The fingerprint.</returns>
    private string Fingerprint(NotificationAddressKind kind, string address) =>
        factory.Services.GetRequiredService<INotificationAddressFingerprints>().Compute(kind, address);

    /// <summary>Runs the sign-on e-mail change detection for one asserted address.</summary>
    /// <param name="subject">The person's subject id.</param>
    /// <param name="email">The asserted address.</param>
    /// <returns>Whether a change was recorded.</returns>
    private async Task<bool> DetectSignOnEmailAsync(string subject, string email)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SignOnEmailChangeDetector>()
            .DetectAsync(subject, email, CancellationToken.None);
    }

    /// <summary>Seeds a due client row for a channel, optionally already failed.</summary>
    /// <param name="plugin">The channel.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="failed">Whether the row is failed for good.</param>
    /// <returns>The row id.</returns>
    private async Task<int> SeedClientRowAsync(string plugin, int clientId, bool failed = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
        var row = NotificationDelivery.CreateForClient(
            $"invoice.paid:{Guid.NewGuid():N}", plugin, NotificationEventKinds.InvoicePaid, "en", "Invoice 42 is paid.", "42",
            clientId, NotificationAddressKind.Phone, now, now);
        if (failed)
        {
            row.Claim(now, NotificationDispatcher.Lease);
            row.MarkFailed("refused", now);
        }

        db.NotificationDeliveries.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    /// <summary>Hands a client notice to the outbox.</summary>
    /// <param name="notice">The notice.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    private async Task EnqueueAsync(ClientChannelNotice notice)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<NotificationOutbox>().EnqueueForClientAsync(notice, CancellationToken.None);
    }

    /// <summary>Runs one dispatcher pass with only the given channel switched on.</summary>
    /// <param name="plugin">The channel's plugin id.</param>
    /// <param name="channel">The channel that records what it is handed.</param>
    /// <returns>A task that completes when the pass ended.</returns>
    private async Task RunDispatcherAsync(string plugin, INotificationChannelPlugin channel)
    {
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var dispatcher = new NotificationDispatcher(
            services.GetRequiredService<IHostpanelDbContext>(),
            new SingleChannelResolver(plugin, channel),
            services.GetRequiredService<ClientNotificationRecipients>(),
            services.GetRequiredService<IOptions<AdminPanelOptions>>(),
            services.GetRequiredService<IClock>(),
            NullLogger<NotificationDispatcher>.Instance);
        await dispatcher.RunAsync(CancellationToken.None);
    }

    /// <summary>Records a client's phone answer through the command handler, as that client.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="granted">The answer.</param>
    /// <returns>The handler's result.</returns>
    private async Task<Result<IReadOnlyList<MyNotificationConsentDto>>> SetConsentAsync(int clientId, bool granted)
    {
        using var scope = factory.Services.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<SetMyNotificationConsentHandler>(
            scope.ServiceProvider, (IClientAccess)new FixedClientAccess(clientId));
        return await handler.HandleAsync(new SetMyNotificationConsentCommand(NotificationAddressKind.Phone, granted), CancellationToken.None);
    }

    /// <summary>Retries a row through the command handler.</summary>
    /// <param name="deliveryId">The row.</param>
    /// <returns>The handler's result.</returns>
    private async Task<Result> RetryAsync(int deliveryId)
    {
        using var scope = factory.Services.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<RetryNotificationDeliveryHandler>(scope.ServiceProvider);
        return await handler.HandleAsync(new RetryNotificationDeliveryCommand(deliveryId), CancellationToken.None);
    }

    /// <summary>Reads a channel's rows.</summary>
    /// <param name="plugin">The channel.</param>
    /// <returns>The rows, oldest first.</returns>
    private async Task<List<NotificationDelivery>> RowsAsync(string plugin)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.NotificationDeliveries.AsNoTracking().Where(d => d.PluginId == plugin).OrderBy(d => d.Id).ToListAsync();
    }

    /// <summary>Reads a client's consents.</summary>
    /// <param name="clientId">The client.</param>
    /// <returns>The consents.</returns>
    private async Task<List<ClientNotificationConsent>> ConsentsAsync(int clientId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ClientNotificationConsents.AsNoTracking().Where(c => c.ClientId == clientId).ToListAsync();
    }

    /// <summary>Reads a client's activity lines containing a phrase.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="phrase">The phrase.</param>
    /// <returns>The matching descriptions.</returns>
    private async Task<List<string>> ActivityAsync(int clientId, string phrase)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == clientId && l.Description.Contains(phrase))
            .Select(l => l.Description)
            .ToListAsync();
    }

    /// <summary>A resolver with exactly one installed, switched-on channel.</summary>
    /// <param name="pluginId">The channel's plugin id.</param>
    /// <param name="channel">The channel.</param>
    private sealed class SingleChannelResolver(string pluginId, INotificationChannelPlugin channel) : INotificationChannelResolver
    {
        /// <inheritdoc/>
        public IReadOnlyList<NotificationChannelInfo> ListInstalled() => [new NotificationChannelInfo(pluginId, "Test channel")];

        /// <inheritdoc/>
        public Task<INotificationChannelPlugin?> ActivateAsync(string id, CancellationToken ct) =>
            Task.FromResult<INotificationChannelPlugin?>(id == pluginId ? channel : null);
    }

    /// <summary>A channel that records every message and reports it delivered.</summary>
    private sealed class RecordingChannel : INotificationChannelPlugin
    {
        /// <summary>Gets the messages handed to the channel.</summary>
        public List<NotificationMessage> Sent { get; } = [];

        /// <inheritdoc/>
        public Task<NotificationDeliveryResult> DeliverAsync(NotificationMessage message, CancellationToken ct)
        {
            Sent.Add(message);
            return Task.FromResult(NotificationDeliveryResult.Delivered());
        }
    }

    /// <summary>Client access that always resolves to one client.</summary>
    /// <param name="clientId">The client.</param>
    private sealed class FixedClientAccess(int clientId) : IClientAccess
    {
        /// <inheritdoc/>
        public Task<ClientPermission> GetCallerPermissionsAsync(CancellationToken ct) => Task.FromResult(ClientPermission.All);

        /// <inheritdoc/>
        public Task<bool> IsIdentityUnavailableAsync(CancellationToken ct) => Task.FromResult(false);

        /// <inheritdoc/>
        public Task<Result<int>> RequireClientIdAsync(CancellationToken ct) => Task.FromResult(Result<int>.Success(clientId));

        /// <inheritdoc/>
        public Task<Result<int>> RequireOwnClientIdAsync(CancellationToken ct) => Task.FromResult(Result<int>.Success(clientId));
    }

    /// <summary>A fingerprint service that always fails, standing in for a failing dependency of the detection.</summary>
    private sealed class ThrowingFingerprints : INotificationAddressFingerprints
    {
        /// <inheritdoc/>
        public string Compute(NotificationAddressKind kind, string address) =>
            throw new InvalidOperationException("Fingerprinting is unavailable.");
    }
}
