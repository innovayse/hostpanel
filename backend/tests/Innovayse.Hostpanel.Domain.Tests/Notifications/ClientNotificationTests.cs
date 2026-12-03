using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Clients.Events;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Tests.Notifications;

/// <summary>Client consent, client deliveries and the staff retry of a failed delivery.</summary>
public sealed class ClientNotificationTests
{
    /// <summary>A fixed moment.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A stand-in fingerprint of the address a consent is given for.</summary>
    private const string OldAddress = "fingerprint-of-old-address";

    /// <summary>A stand-in fingerprint of the address the client changed to.</summary>
    private const string NewAddress = "fingerprint-of-new-address";

    /// <summary>Opting in and out stamps each moment; repeating an answer keeps its timestamp.</summary>
    [Fact]
    public void Consent_StampsEachChange_AndIgnoresARepeat()
    {
        var consent = ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, true, Now, OldAddress);
        consent.IsGranted.Should().BeTrue();
        consent.GrantedAt.Should().Be(Now);

        consent.Set(true, Now.AddHours(1), OldAddress).Should().BeFalse();
        consent.GrantedAt.Should().Be(Now);

        consent.Set(false, Now.AddHours(2), null).Should().BeTrue();
        consent.IsGranted.Should().BeFalse();
        consent.RevokedAt.Should().Be(Now.AddHours(2));
    }

    /// <summary>
    /// A granted consent covers only the address it was given for: a changed address is not covered, whether or not the
    /// change has been handled, and no address at all is never covered.
    /// </summary>
    [Fact]
    public void Consent_CoversOnlyTheAddressItWasGivenFor()
    {
        var consent = ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, true, Now, OldAddress);

        consent.AddressFingerprint.Should().Be(OldAddress);
        consent.Covers(OldAddress).Should().BeTrue();
        consent.Covers(NewAddress).Should().BeFalse();
        consent.Covers(null).Should().BeFalse();
    }

    /// <summary>An opt-in needs the address it is given for: without one it is refused, on creation and on a change.</summary>
    [Fact]
    public void Consent_GrantedWithoutAnAddress_Throws()
    {
        FluentActions.Invoking(() => ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, true, Now, null))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, true, Now, "  "))
            .Should().Throw<ArgumentException>();

        var refused = ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, false, Now, null);
        FluentActions.Invoking(() => refused.Set(true, Now.AddHours(1), null)).Should().Throw<ArgumentException>();
        refused.IsGranted.Should().BeFalse();
        refused.Covers(null).Should().BeFalse();
    }

    /// <summary>
    /// Agreeing again for another address is a new agreement for that address, stamped; an opt-out forgets the address,
    /// and so does a withdrawal for an address change.
    /// </summary>
    [Fact]
    public void Consent_ReGrantForAnotherAddress_MovesTheFingerprint_AndWithdrawalsForgetIt()
    {
        var consent = ClientNotificationConsent.Create(7, NotificationAddressKind.Email, true, Now, OldAddress);

        consent.Set(true, Now.AddHours(1), NewAddress).Should().BeTrue();
        consent.GrantedAt.Should().Be(Now.AddHours(1));
        consent.Covers(NewAddress).Should().BeTrue();
        consent.Covers(OldAddress).Should().BeFalse();

        consent.Set(false, Now.AddHours(2), NewAddress).Should().BeTrue();
        consent.AddressFingerprint.Should().BeNull();
        consent.Covers(NewAddress).Should().BeFalse();

        consent.Set(true, Now.AddHours(3), NewAddress).Should().BeTrue();
        consent.RevokeForAddressChange(Now.AddHours(4)).Should().BeTrue();
        consent.AddressFingerprint.Should().BeNull();
        consent.Covers(NewAddress).Should().BeFalse();
    }

    /// <summary>A consent needs a real client and a defined kind.</summary>
    [Fact]
    public void Consent_RefusesABadClientOrKind()
    {
        FluentActions.Invoking(() => ClientNotificationConsent.Create(0, NotificationAddressKind.Phone, true, Now, OldAddress))
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => ClientNotificationConsent.Create(1, (NotificationAddressKind)0, true, Now, OldAddress))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>A client delivery keeps the client and the kind of address, never an address or an admin link.</summary>
    [Fact]
    public void ClientDelivery_KeepsClientAndKindOnly()
    {
        var row = NotificationDelivery.CreateForClient(
            "invoice.paid:abc", "channel", "invoice.paid", "en", "Paid", "12", 7, NotificationAddressKind.Phone, Now, Now);

        row.Audience.Should().Be(NotificationDeliveryAudience.Client);
        row.ClientId.Should().Be(7);
        row.AddressKind.Should().Be(NotificationAddressKind.Phone);
        row.AdminPath.Should().BeNull();
    }

    /// <summary>A failed row goes back in the queue with fresh attempts; any other status cannot be retried.</summary>
    [Fact]
    public void Retry_OnlyFromFailed()
    {
        var row = NotificationDelivery.Create("k:1", "channel", "order.created", "en", "x", null, null, Now, Now);
        FluentActions.Invoking(() => row.Retry(Now)).Should().Throw<InvalidOperationException>();

        row.Claim(Now, TimeSpan.FromMinutes(1));
        row.MarkFailed("refused", Now);
        row.Retry(Now.AddMinutes(5));

        row.Status.Should().Be(NotificationDeliveryStatus.Pending);
        row.Attempts.Should().Be(0);
        row.CompletedAt.Should().BeNull();
        row.IsDue(Now.AddMinutes(5)).Should().BeTrue();
    }

    /// <summary>A channel without a client address kind tells clients about nothing.</summary>
    [Fact]
    public void Subscription_WithoutAddressKind_SendsNothingToClients()
    {
        var subscription = NotificationChannelSubscription.Create("channel", "en", ["order.created"]);
        subscription.UpdateClientDelivery(null, ["invoice.paid"]);
        subscription.ReceivesForClient("invoice.paid").Should().BeFalse();

        subscription.UpdateClientDelivery(NotificationAddressKind.Phone, ["invoice.paid", "invoice.paid"]);
        subscription.ClientEventKinds.Should().Equal("invoice.paid");
        subscription.ReceivesForClient("invoice.paid").Should().BeTrue();
    }

    /// <summary>
    /// A changed address withdraws a granted consent, stamped and marked as caused by the change; the next opt-in clears the
    /// mark. A consent that is not granted is left alone.
    /// </summary>
    [Fact]
    public void Consent_RevokedForAddressChange_IsStampedAndClearedByOptIn()
    {
        var consent = ClientNotificationConsent.Create(7, NotificationAddressKind.Phone, true, Now, OldAddress);

        consent.RevokeForAddressChange(Now.AddHours(1)).Should().BeTrue();
        consent.IsGranted.Should().BeFalse();
        consent.RevokedAt.Should().Be(Now.AddHours(1));
        consent.AddressChangedAt.Should().Be(Now.AddHours(1));

        consent.RevokeForAddressChange(Now.AddHours(2)).Should().BeFalse();
        consent.RevokedAt.Should().Be(Now.AddHours(1));

        consent.Set(true, Now.AddHours(3), NewAddress).Should().BeTrue();
        consent.IsGranted.Should().BeTrue();
        consent.AddressChangedAt.Should().BeNull();
    }

    /// <summary>A client's own opt-out is not marked as caused by an address change.</summary>
    [Fact]
    public void Consent_OwnOptOut_IsNotAnAddressChange()
    {
        var consent = ClientNotificationConsent.Create(7, NotificationAddressKind.Email, true, Now, OldAddress);

        consent.Set(false, Now.AddHours(1), null);

        consent.AddressChangedAt.Should().BeNull();
        consent.RevokeForAddressChange(Now.AddHours(2)).Should().BeFalse();
        consent.AddressChangedAt.Should().BeNull();
    }

    /// <summary>A saved client whose phone number changes raises one event; the same number again raises nothing.</summary>
    [Fact]
    public void Client_PhoneChange_RaisesEventOnlyWhenTheNumberChanges()
    {
        var client = SavedClient();

        client.Update("Jane", "Doe", null, "+37455000001", Now);
        client.DomainEvents.Should().BeEmpty();

        client.Update("Jane", "Doe", null, "+37455000002", Now);
        client.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(new ClientPhoneChangedEvent(5, Now));

        client.ClearDomainEvents();
        client.Update("Jane", "Doe", null, null, Now);
        client.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ClientPhoneChangedEvent>();
    }

    /// <summary>A client not yet saved has no consents, so setting its first number raises nothing.</summary>
    [Fact]
    public void Client_PhoneOnNewClient_RaisesNothing()
    {
        var client = Client.Create("user-1", "Jane", "Doe", "jane@example.com", Now);
        client.ClearDomainEvents();

        client.Update("Jane", "Doe", null, "+37455000001", Now);

        client.DomainEvents.Should().BeEmpty();
    }

    /// <summary>Recording an e-mail change raises the event for the client.</summary>
    [Fact]
    public void Client_RecordEmailChanged_RaisesEvent()
    {
        var client = SavedClient();

        client.RecordEmailChanged(Now);

        client.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(new ClientEmailChangedEvent(5, Now));
    }

    /// <summary>A client as if loaded from the database: id 5, a first phone number set, no pending events.</summary>
    /// <returns>The client.</returns>
    private static Client SavedClient()
    {
        var client = Client.Create("user-1", "Jane", "Doe", "jane@example.com", Now);
        client.Update("Jane", "Doe", null, "+37455000001", Now);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(client, 5);
        client.ClearDomainEvents();
        return client;
    }
}
