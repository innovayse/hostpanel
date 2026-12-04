using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// Unit tests for <see cref="PendingGatewayRefund"/> and for <see cref="Invoice.HandOffGatewayRefund"/>, which releases a
/// gateway refund's claim once the refund is pending at the gateway.
/// </summary>
public sealed class PendingGatewayRefundTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A new record is pending and keeps what it was given.</summary>
    [Fact]
    public void Create_IsPending()
    {
        var refund = NewRefund();

        refund.Status.Should().Be(PendingGatewayRefundStatus.Pending);
        refund.IsPending.Should().BeTrue();
        refund.ClaimUrl.Should().Be("https://pay.example.com/claim/1");
        refund.CreatedAt.Should().Be(Now);
        refund.ResolvedAt.Should().BeNull();
    }

    /// <summary>A required text that is empty is refused.</summary>
    [Fact]
    public void Create_EmptyReference_Throws()
    {
        var act = () => PendingGatewayRefund.Create(
            1, "gw", "order-1", "refund-1", 10m, 1000, 0, null, " ", null, null, Now);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>An amount of zero is refused.</summary>
    [Fact]
    public void Create_ZeroAmount_Throws()
    {
        var act = () => PendingGatewayRefund.Create(
            1, "gw", "order-1", "refund-1", 0m, 0, 0, null, "ref-1", null, null, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>A still pending answer notes the check and keeps a new link, but never drops the old one for none.</summary>
    [Fact]
    public void StillPending_KeepsTheNewestLink()
    {
        var refund = NewRefund();

        refund.StillPending(null, Now.AddMinutes(5));
        refund.ClaimUrl.Should().Be("https://pay.example.com/claim/1");
        refund.StillPending("https://pay.example.com/claim/2", Now.AddMinutes(10));

        refund.ClaimUrl.Should().Be("https://pay.example.com/claim/2");
        refund.CheckedAt.Should().Be(Now.AddMinutes(10));
        refund.IsPending.Should().BeTrue();
    }

    /// <summary>Completing ends the record; a final status never changes again.</summary>
    [Fact]
    public void Complete_IsFinal()
    {
        var refund = NewRefund();

        refund.Complete(Now.AddHours(1));

        refund.Status.Should().Be(PendingGatewayRefundStatus.Completed);
        refund.ResolvedAt.Should().Be(Now.AddHours(1));
        ((Action)(() => refund.Fail(Now))).Should().Throw<InvalidOperationException>();
        ((Action)(() => refund.StillPending(null, Now))).Should().Throw<InvalidOperationException>();
    }

    /// <summary>Failing ends the record.</summary>
    [Fact]
    public void Fail_IsFinal()
    {
        var refund = NewRefund();

        refund.Fail(Now.AddHours(1));

        refund.Status.Should().Be(PendingGatewayRefundStatus.Failed);
        ((Action)(() => refund.Complete(Now))).Should().Throw<InvalidOperationException>();
    }

    /// <summary>Each transition raises the one event the payer's email reacts to.</summary>
    [Fact]
    public void Transitions_RaiseTheirEvent()
    {
        var refund = NewRefund();
        refund.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new PendingGatewayRefundCreatedEvent(0, 1, 10m, "https://pay.example.com/claim/1") { OccurredAt = Now });

        refund.ClearDomainEvents();
        refund.Complete(Now.AddHours(1));
        refund.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new PendingGatewayRefundCompletedEvent(0, 1, 10m) { OccurredAt = Now.AddHours(1) });

        var failed = NewRefund();
        failed.ClearDomainEvents();
        failed.Fail(Now.AddHours(2));
        failed.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new PendingGatewayRefundFailedEvent(0, 1, 10m) { OccurredAt = Now.AddHours(2) });
    }

    /// <summary>A check that finds the refund still pending raises nothing.</summary>
    [Fact]
    public void StillPending_RaisesNothing()
    {
        var refund = NewRefund();
        refund.ClearDomainEvents();

        refund.StillPending(null, Now.AddMinutes(5));

        refund.DomainEvents.Should().BeEmpty();
    }

    /// <summary>Handing off a gateway refund releases the claim and its id, so the next refund gets a new id.</summary>
    [Fact]
    public void HandOffGatewayRefund_ReleasesTheClaim()
    {
        var invoice = Paid();
        var first = invoice.BeginGatewayRefund(Now, 40m);

        invoice.HandOffGatewayRefund(first);

        invoice.PendingRefundId.Should().BeNull();
        invoice.PendingRefundAmount.Should().BeNull();
        invoice.IsRefundInFlight(Now).Should().BeFalse();
        invoice.BeginGatewayRefund(Now, 40m).Should().NotBe(first);
    }

    /// <summary>Handing off with an id the claim no longer holds changes nothing.</summary>
    [Fact]
    public void HandOffGatewayRefund_OtherId_ChangesNothing()
    {
        var invoice = Paid();
        var id = invoice.BeginGatewayRefund(Now, 40m);

        invoice.HandOffGatewayRefund(Guid.NewGuid());

        invoice.PendingRefundId.Should().Be(id);
        invoice.IsRefundInFlight(Now).Should().BeTrue();
    }

    /// <summary>A check that changes nothing else is stamped, so the scheduled pass moves on; a final refund refuses it.</summary>
    [Fact]
    public void MarkChecked_StampsTheCheckOnly()
    {
        var refund = NewRefund();

        refund.MarkChecked(Now.AddMinutes(15));

        refund.CheckedAt.Should().Be(Now.AddMinutes(15));
        refund.Status.Should().Be(PendingGatewayRefundStatus.Pending);
        refund.Complete(Now.AddMinutes(20));
        var again = () => refund.MarkChecked(Now.AddMinutes(30));
        again.Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// A refund the invoice refuses moves to NeedsAttention with its reason, keeps its amount reserved, is no longer pending
    /// and raises the staff event.
    /// </summary>
    [Fact]
    public void RequireAttention_KeepsTheReservationAndRaisesTheEvent()
    {
        var refund = NewRefund();
        refund.ClearDomainEvents();

        refund.RequireAttention("The invoice is not paid.", Now.AddHours(1));

        refund.Status.Should().Be(PendingGatewayRefundStatus.NeedsAttention);
        refund.IsPending.Should().BeFalse();
        refund.AttentionReason.Should().Be("The invoice is not paid.");
        refund.CheckedAt.Should().Be(Now.AddHours(1));
        refund.ResolvedAt.Should().BeNull();
        PendingGatewayRefund.ReservesAmount.Compile()(refund).Should().BeTrue();
        refund.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new PendingGatewayRefundNeedsAttentionEvent(0, 1, 10m, "gw", "The invoice is not paid.") { OccurredAt = Now.AddHours(1) });
        var complete = () => refund.Complete(Now.AddHours(2));
        complete.Should().Throw<InvalidOperationException>();
    }

    /// <summary>A long reason is trimmed to what the table holds; an empty one is refused.</summary>
    [Fact]
    public void RequireAttention_TrimsALongReasonAndRefusesAnEmptyOne()
    {
        var refund = NewRefund();
        var empty = () => NewRefund().RequireAttention(" ", Now);

        refund.RequireAttention(new string('x', PendingGatewayRefund.MaxAttentionReasonLength + 50), Now);

        refund.AttentionReason!.Length.Should().Be(PendingGatewayRefund.MaxAttentionReasonLength);
        empty.Should().Throw<ArgumentException>();
    }

    /// <summary>Only a pending or attention refund reserves its amount; a completed or failed one does not.</summary>
    [Fact]
    public void ReservesAmount_HoldsPendingAndAttentionOnly()
    {
        var reserves = PendingGatewayRefund.ReservesAmount.Compile();
        var completed = NewRefund();
        completed.Complete(Now);
        var failed = NewRefund();
        failed.Fail(Now);

        reserves(NewRefund()).Should().BeTrue();
        reserves(completed).Should().BeFalse();
        reserves(failed).Should().BeFalse();
    }

    /// <summary>An overdue refund raises the staff alert once, with the whole hours it has been pending; a final one never.</summary>
    [Fact]
    public void AlertOverdue_RaisesOnce()
    {
        var refund = NewRefund();
        refund.ClearDomainEvents();

        refund.AlertOverdue(Now.AddHours(73.5)).Should().BeTrue();
        refund.AlertOverdue(Now.AddHours(80)).Should().BeFalse();

        refund.OverdueAlertedAt.Should().Be(Now.AddHours(73.5));
        refund.DomainEvents.Should().ContainSingle().Which.Should().Be(
            new PendingGatewayRefundOverdueEvent(0, 1, 10m, "gw", 73) { OccurredAt = Now.AddHours(73.5) });
        var failed = NewRefund();
        failed.Fail(Now);
        failed.AlertOverdue(Now.AddHours(100)).Should().BeFalse();
    }

    /// <summary>Creates a pending refund of 10 USD.</summary>
    /// <returns>The record.</returns>
    private static PendingGatewayRefund NewRefund()
    {
        return PendingGatewayRefund.Create(
            1, "gw", "order-1", "refund-1", 10m, 1000, 0, null, "ref-1", "https://pay.example.com/claim/1", "note", Now);
    }

    /// <summary>Creates a Paid USD invoice of 100.</summary>
    /// <returns>The invoice.</returns>
    private static Invoice Paid()
    {
        var invoice = Invoice.Create(clientId: 1, dueDate: Now.AddDays(7), currency: "USD", issuedAt: Now);
        invoice.AddItem("Hosting Plan", unitPrice: 100m, quantity: 1);
        invoice.RecordPaidHistory("ref", Now);
        return invoice;
    }
}
