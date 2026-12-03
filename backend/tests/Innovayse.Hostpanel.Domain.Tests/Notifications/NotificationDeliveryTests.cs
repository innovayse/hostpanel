using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Notifications;

/// <summary>
/// The <see cref="NotificationDelivery"/> lifecycle: create, claim, delivered, skipped, failed for good, retry with the
/// host back-off or the channel's wait, the final failure after the last attempt and an abandoned claim.
/// </summary>
public sealed class NotificationDeliveryTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The claim lease every test dispatcher takes.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);

    /// <summary>A new row is pending and due at once, with its values kept.</summary>
    [Fact]
    public void Create_IsPendingAndDue()
    {
        var row = NewRow();

        row.Status.Should().Be(NotificationDeliveryStatus.Pending);
        row.IsDue(Now).Should().BeTrue();
        row.Attempts.Should().Be(0);
        row.AdminPath.Should().Be("/billing/invoices/42/view");
    }

    /// <summary>A text longer than the column is cut, and an admin path that is not rooted is refused.</summary>
    [Fact]
    public void Create_CutsTextAndRefusesUnrootedPath()
    {
        var row = NotificationDelivery.Create("e", "chat", "invoice.paid", "en", new string('x', 1200), null, null, Now, Now);
        var build = () => NotificationDelivery.Create("e", "chat", "invoice.paid", "en", "t", null, "//evil.example", Now, Now);

        row.Text.Length.Should().Be(NotificationDelivery.TextMaxLength);
        build.Should().Throw<ArgumentException>();
    }

    /// <summary>A claimed row that the channel accepted is delivered and no longer due.</summary>
    [Fact]
    public void Claim_ThenDelivered_IsFinal()
    {
        var row = NewRow();

        row.Claim(Now, Lease).Should().BeTrue();
        row.MarkDelivered(Now);

        row.Status.Should().Be(NotificationDeliveryStatus.Delivered);
        row.CompletedAt.Should().Be(Now);
        row.IsDue(Now.AddDays(1)).Should().BeFalse();
    }

    /// <summary>A skip and a permanent failure are final and keep the channel's reason.</summary>
    [Fact]
    public void SkippedAndFailed_AreFinalWithReason()
    {
        var skipped = NewRow();
        skipped.Claim(Now, Lease);
        skipped.MarkSkipped("audience_not_supported", Now);

        var failed = NewRow();
        failed.Claim(Now, Lease);
        failed.MarkFailed("invalid_recipient", Now);

        skipped.Status.Should().Be(NotificationDeliveryStatus.Skipped);
        skipped.LastErrorCode.Should().Be("audience_not_supported");
        failed.Status.Should().Be(NotificationDeliveryStatus.Failed);
        failed.LastErrorCode.Should().Be("invalid_recipient");
    }

    /// <summary>A retry waits the host back-off, or longer when the channel asked for longer, never past the cap.</summary>
    [Fact]
    public void MarkRetry_WaitsBackoffOrChannelWait()
    {
        var host = NewRow();
        host.Claim(Now, Lease);
        host.MarkRetry("busy", null, Now);

        var asked = NewRow();
        asked.Claim(Now, Lease);
        asked.MarkRetry("rate_limited", TimeSpan.FromMinutes(10), Now);

        var huge = NewRow();
        huge.Claim(Now, Lease);
        huge.MarkRetry("rate_limited", TimeSpan.FromDays(3), Now);

        host.Status.Should().Be(NotificationDeliveryStatus.Pending);
        host.NextAttemptAt.Should().Be(Now + NotificationDelivery.InitialBackoff);
        asked.NextAttemptAt.Should().Be(Now + TimeSpan.FromMinutes(10));
        huge.NextAttemptAt.Should().Be(Now + NotificationDelivery.MaxBackoff);
    }

    /// <summary>After the last allowed attempt a retry becomes the final failure.</summary>
    [Fact]
    public void MarkRetry_AfterMaxAttempts_Fails()
    {
        var row = NewRow();
        var at = Now;
        for (var i = 0; i < NotificationDelivery.MaxAttempts; i++)
        {
            row.Claim(at, Lease).Should().BeTrue();
            row.MarkRetry("busy", null, at);
            at = row.NextAttemptAt;
        }

        row.Status.Should().Be(NotificationDeliveryStatus.Failed);
        row.Attempts.Should().Be(NotificationDelivery.MaxAttempts);
    }

    /// <summary>A claim whose lease ran out without an answer is counted as abandoned, not claimed again at once.</summary>
    [Fact]
    public void Claim_ExpiredLease_RecordsAbandonedAttempt()
    {
        var row = NewRow();
        row.Claim(Now, Lease);

        var claimed = row.Claim(Now + Lease, Lease);

        claimed.Should().BeFalse();
        row.Status.Should().Be(NotificationDeliveryStatus.Pending);
        row.LastErrorCode.Should().Be("attempt_abandoned");
    }

    /// <summary>An outcome for a row nobody claimed is refused.</summary>
    [Fact]
    public void Outcome_WithoutClaim_Throws()
    {
        var act = () => NewRow().MarkDelivered(Now);

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>The subscription keeps each kind once, in order, and answers whether it receives one.</summary>
    [Fact]
    public void Subscription_KeepsKindsOnce()
    {
        var subscription = NotificationChannelSubscription.Create(
            "chat", "hy", ["ticket.opened", "invoice.paid", "ticket.opened"]);

        subscription.EventKinds.Should().Equal("invoice.paid", "ticket.opened");
        subscription.Receives("invoice.paid").Should().BeTrue();
        subscription.Receives("order.created").Should().BeFalse();
        subscription.Locale.Should().Be("hy");
    }

    /// <summary>Builds the row most tests start from.</summary>
    /// <returns>A pending row due at <see cref="Now"/>.</returns>
    private static NotificationDelivery NewRow()
    {
        return NotificationDelivery.Create(
            "invoice.paid:abc", "chat", "invoice.paid", "en", "Invoice #42 was paid", "42", "/billing/invoices/42/view", Now, Now);
    }
}
