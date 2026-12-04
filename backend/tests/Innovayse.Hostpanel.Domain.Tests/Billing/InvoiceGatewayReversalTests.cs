using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// Unit tests for the mark that tells staff once per session that a gateway reported a settled payment as reversed
/// (<see cref="Invoice.GatewayReversalNotifiedAt"/>), and for what an invoice shows of a refund through its gateway
/// (<see cref="Invoice.ShowsRefundThrough"/>), which decides whether a reversal is news.
/// </summary>
public sealed class InvoiceGatewayReversalTests
{
    /// <summary>The hosted gateway module the invoices in these tests were paid through.</summary>
    private const string HostedGateway = "bank-gateway";

    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The references the payment of the first session (order-1, transaction tx-1) is recorded under.</summary>
    private static readonly string[] Session1 = ["order-1", "tx-1"];

    /// <summary>The references the payment of the second session (order-2, transaction tx-2) is recorded under.</summary>
    private static readonly string[] Session2 = ["order-2", "tx-2"];

    /// <summary>Creates a USD invoice of one line at 100, with a gateway session open on it.</summary>
    /// <returns>The unpaid invoice.</returns>
    private static Invoice WithSession()
    {
        var invoice = Invoice.Create(clientId: 1, dueDate: Now.AddDays(7), currency: "USD", issuedAt: Now);
        invoice.AddItem("Hosting Plan", unitPrice: 100m, quantity: 1);
        invoice.SetGatewaySession(HostedGateway, "order-1", Now);
        return invoice;
    }

    /// <summary>Creates the invoice of <see cref="WithSession"/> and settles it through the gateway.</summary>
    /// <returns>The invoice paid through <see cref="HostedGateway"/>.</returns>
    private static Invoice PaidThroughTheGateway()
    {
        var invoice = WithSession();
        invoice.Settle(HostedGateway, "tx-1", Now, TransactionSource.GatewayPayment);
        return invoice;
    }

    /// <summary>A session nobody was told about has no mark.</summary>
    [Fact]
    public void GatewayReversalNotifiedAt_IsUnsetByDefault()
    {
        WithSession().GatewayReversalNotifiedAt.Should().BeNull();
    }

    /// <summary>Marking records the moment staff were told, and nothing else on the invoice moves.</summary>
    [Fact]
    public void MarkGatewayReversalNotified_RecordsTheMomentAndLeavesTheInvoicePaid()
    {
        var invoice = PaidThroughTheGateway();

        invoice.MarkGatewayReversalNotified(Now.AddHours(1));

        invoice.GatewayReversalNotifiedAt.Should().Be(Now.AddHours(1));
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        invoice.WasPaidThrough(HostedGateway).Should().BeTrue();
    }

    /// <summary>A new session starts clean: it is told again if its payment is reversed.</summary>
    [Fact]
    public void SetGatewaySession_ClearsTheMark()
    {
        var invoice = WithSession();
        invoice.MarkGatewayReversalNotified(Now);

        invoice.SetGatewaySession(HostedGateway, "order-2", Now.AddMinutes(5));

        invoice.GatewayReversalNotifiedAt.Should().BeNull();
    }

    /// <summary>An invoice paid through the gateway with no refund shows none, so a reversal is news.</summary>
    [Fact]
    public void ShowsRefundThrough_PaidWithNoRefund_IsFalse()
    {
        PaidThroughTheGateway().ShowsRefundThrough(HostedGateway, Now.AddHours(1)).Should().BeFalse();
    }

    /// <summary>A refund recorded through the gateway explains a reversal.</summary>
    [Fact]
    public void ShowsRefundThrough_PartialRefundThroughTheGateway_IsTrue()
    {
        var invoice = PaidThroughTheGateway();
        invoice.AddRefund(Now.AddHours(1), HostedGateway, "refund-1", 40m, 0m, null, false, TransactionSource.GatewayRefund);

        invoice.ShowsRefundThrough(HostedGateway, Now.AddHours(2)).Should().BeTrue();
    }

    /// <summary>A refund through another gateway or by hand is not a refund through this one, while the invoice is not refunded in full.</summary>
    [Fact]
    public void ShowsRefundThrough_RefundByHand_IsFalseForTheGateway()
    {
        var invoice = PaidThroughTheGateway();
        invoice.AddRefund(Now.AddHours(1), PaymentMethodNames.Manual, "refund-1", 40m, 0m, null, false, TransactionSource.Manual);

        invoice.ShowsRefundThrough(HostedGateway, Now.AddHours(2)).Should().BeFalse();
    }

    /// <summary>A refund still waiting for its gateway explains a reversal that arrives before it is recorded.</summary>
    [Fact]
    public void ShowsRefundThrough_RefundInFlight_IsTrue()
    {
        var invoice = PaidThroughTheGateway();
        invoice.BeginGatewayRefund(Now.AddHours(1), 40m);

        invoice.ShowsRefundThrough(HostedGateway, Now.AddHours(1).AddSeconds(1)).Should().BeTrue();
    }

    /// <summary>An invoice refunded in full shows a refund whichever way the money went back.</summary>
    [Fact]
    public void ShowsRefundThrough_RefundedInFull_IsTrue()
    {
        var invoice = PaidThroughTheGateway();
        invoice.AddRefund(Now.AddHours(1), PaymentMethodNames.Manual, "refund-1", 100m, 0m, null, false, TransactionSource.Manual);

        invoice.Status.Should().Be(InvoiceStatus.Refunded);
        invoice.ShowsRefundThrough(HostedGateway, Now.AddDays(2)).Should().BeTrue();
    }

    /// <summary>A plain payment through the gateway, untouched since, can be reversed without a person deciding.</summary>
    [Fact]
    public void CanReverseGatewayPayment_PaidThroughTheGateway_IsTrue()
    {
        PaidThroughTheGateway().CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false).Should().BeTrue();
    }

    /// <summary>An invoice that was never paid has nothing to reverse.</summary>
    [Fact]
    public void CanReverseGatewayPayment_Unpaid_IsFalse()
    {
        WithSession().CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>A payment taken through another gateway is not this gateway's to reverse.</summary>
    [Fact]
    public void CanReverseGatewayPayment_PaidThroughAnotherGateway_IsFalse()
    {
        PaidThroughTheGateway().CanReverseGatewayPayment("other-gateway", Now.AddHours(1), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>A credit top-up already put its money on the client's balance, so staff decide instead.</summary>
    [Fact]
    public void CanReverseGatewayPayment_CreditTopUp_IsFalse()
    {
        var invoice = Invoice.CreateCreditTopUp(clientId: 1, amount: 50m, currency: "USD", issuedAt: Now, dueDate: Now.AddDays(7));
        invoice.SetGatewaySession(HostedGateway, "order-1", Now);
        invoice.Settle(HostedGateway, "tx-1", Now, TransactionSource.GatewayPayment);

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>After a partial refund the host cannot tell its own refund from the gateway's reversal.</summary>
    [Fact]
    public void CanReverseGatewayPayment_PartialRefund_IsFalse()
    {
        var invoice = PaidThroughTheGateway();
        invoice.AddRefund(Now.AddHours(1), HostedGateway, "refund-1", 40m, 0m, null, false, TransactionSource.GatewayRefund);

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(2), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>A credit note against the invoice already gave part of it back as credit.</summary>
    [Fact]
    public void CanReverseGatewayPayment_CreditNote_IsFalse()
    {
        var invoice = PaidThroughTheGateway();
        invoice.AddCreditNoted(30m, Now.AddHours(1), 0m);

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(2), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>A refund still holding its claim (waiting for the gateway) may be what the gateway reports.</summary>
    [Fact]
    public void CanReverseGatewayPayment_RefundClaimInFlight_IsFalse()
    {
        var invoice = PaidThroughTheGateway();
        invoice.BeginGatewayRefund(Now.AddHours(1), 40m);

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1).AddSeconds(1), hasPendingGatewayRefund: false).Should().BeFalse();
    }

    /// <summary>
    /// Reversing records a reversal of the whole gateway payment, reopens the invoice so it owes the amount again, clears
    /// the session, and hands back a money-out ledger row that never touches the credit balance.
    /// </summary>
    [Fact]
    public void ReverseGatewayPayment_ReopensTheInvoiceAndReturnsTheLedgerRow()
    {
        var invoice = PaidThroughTheGateway();

        var ledger = invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);

        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
        invoice.PaidAt.Should().BeNull();
        invoice.PaymentsRecorded.Should().Be(0m);
        invoice.AmountDue.Should().Be(invoice.Total);
        invoice.RefundableThrough(HostedGateway).Should().Be(0m);
        var reversal = invoice.Transactions.Should().ContainSingle(t => t.Type == InvoiceTransactionType.Reversal).Which;
        reversal.Amount.Should().Be(100m);
        reversal.Gateway.Should().Be(HostedGateway);
        reversal.TransactionId.Should().Be("tx-1");

        ledger.Source.Should().Be(TransactionSource.GatewayReversal);
        ledger.AmountOut.Should().Be(100m);
        ledger.AmountIn.Should().Be(0m);
        ledger.TransactionId.Should().Be("tx-1");
        ledger.Currency.Should().Be("USD");
    }

    /// <summary>A second reversal finds nothing left to reverse and is refused, so money is never taken back twice.</summary>
    [Fact]
    public void ReverseGatewayPayment_Twice_IsRefused()
    {
        var invoice = PaidThroughTheGateway();
        invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(2), hasPendingGatewayRefund: false).Should().BeFalse();
        var act = () => invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(2), hasPendingGatewayRefund: false);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(BillingErrors.InvoiceNotPaid);
        invoice.Transactions.Count(t => t.Type == InvoiceTransactionType.Reversal).Should().Be(1);
    }

    /// <summary>An unpaid invoice refuses a reversal and is left untouched.</summary>
    [Fact]
    public void ReverseGatewayPayment_Unpaid_IsRefused()
    {
        var invoice = WithSession();

        var act = () => invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(BillingErrors.InvoiceNotPaid);
        invoice.Transactions.Should().BeEmpty();
    }

    /// <summary>A reopened invoice paid again through the gateway can be reversed again, only for the new payment.</summary>
    [Fact]
    public void ReverseGatewayPayment_AfterPayingAgain_ReversesOnlyTheNewPayment()
    {
        var invoice = PaidThroughTheGateway();
        invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);
        invoice.SetGatewaySession(HostedGateway, "order-2", Now.AddHours(2));
        invoice.Settle(HostedGateway, "tx-2", Now.AddHours(2), TransactionSource.GatewayPayment);

        invoice.Status.Should().Be(InvoiceStatus.Paid);
        var ledger = invoice.ReverseGatewayPayment(HostedGateway, Session2, Now.AddHours(3), hasPendingGatewayRefund: false);

        ledger.AmountOut.Should().Be(100m);
        ledger.TransactionId.Should().Be("tx-2");
        invoice.PaymentsRecorded.Should().Be(0m);
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
    }

    /// <summary>A refund handed off to the gateway and still waiting for its payout makes a reversal ambiguous.</summary>
    [Fact]
    public void CanReverseGatewayPayment_WhileAGatewayRefundIsPending_IsFalse()
    {
        var invoice = PaidThroughTheGateway();

        invoice.CanReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: true).Should().BeFalse();
        var act = () => invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: true);
        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(BillingErrors.InvoiceNotPaid);
    }

    /// <summary>
    /// Two sessions of the same gateway paid the invoice in parts; reversing the second reverses only its payment, under its
    /// own reference, and the first session's payment stays paid.
    /// </summary>
    [Fact]
    public void ReverseGatewayPayment_TwoSessionsOfOneGateway_ReversesOnlyTheReadSession()
    {
        var invoice = WithSession();
        invoice.AddPayment(Now, HostedGateway, "tx-1", 40m, 0m, null, TransactionSource.GatewayPayment);
        invoice.SetGatewaySession(HostedGateway, "order-2", Now.AddMinutes(5));
        invoice.Settle(HostedGateway, "tx-2", Now.AddMinutes(5), TransactionSource.GatewayPayment);
        invoice.Status.Should().Be(InvoiceStatus.Paid);

        var ledger = invoice.ReverseGatewayPayment(HostedGateway, Session2, Now.AddHours(1), hasPendingGatewayRefund: false);

        ledger.AmountOut.Should().Be(60m);
        ledger.TransactionId.Should().Be("tx-2");
        var reversal = invoice.Transactions.Should().ContainSingle(t => t.Type == InvoiceTransactionType.Reversal).Which;
        reversal.Amount.Should().Be(60m);
        reversal.TransactionId.Should().Be("tx-2");
        invoice.PaymentsRecorded.Should().Be(40m);
        invoice.AmountDue.Should().Be(60m);
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
    }

    /// <summary>A session that recorded no payment on the invoice has nothing to reverse, even though the gateway took other payments.</summary>
    [Fact]
    public void CanReverseGatewayPayment_SessionWithoutPayment_IsFalse()
    {
        var invoice = PaidThroughTheGateway();

        invoice.CanReverseGatewayPayment(HostedGateway, Session2, Now.AddHours(1), hasPendingGatewayRefund: false).Should().BeFalse();
        var act = () => invoice.ReverseGatewayPayment(HostedGateway, Session2, Now.AddHours(1), hasPendingGatewayRefund: false);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(BillingErrors.InvoiceNotPaid);
        invoice.Status.Should().Be(InvoiceStatus.Paid);
    }

    /// <summary>A payment recorded under the session's order id (the gateway reported no transaction id) is the session's.</summary>
    [Fact]
    public void ReverseGatewayPayment_PaymentRecordedUnderTheOrderId_IsReversed()
    {
        var invoice = WithSession();
        invoice.Settle(HostedGateway, "order-1", Now, TransactionSource.GatewayPayment);

        var ledger = invoice.ReverseGatewayPayment(HostedGateway, ["order-1"], Now.AddHours(1), hasPendingGatewayRefund: false);

        ledger.AmountOut.Should().Be(100m);
        ledger.TransactionId.Should().Be("order-1");
    }

    /// <summary>
    /// A session that took more than was left to pay applied only the remainder to the invoice (the rest went to the
    /// client's balance outside it), so its reversal takes back only that remainder: the invoice owes it again, and the
    /// earlier payment stays.
    /// </summary>
    [Fact]
    public void ReverseGatewayPayment_SessionThatOverpaid_TakesBackOnlyWhatItAppliedToTheInvoice()
    {
        var invoice = WithSession();
        invoice.AddPayment(Now, HostedGateway, "earlier-1", 70m, 0m, null, TransactionSource.GatewayPayment);

        // The session was opened for 100 but only 30 was still due when it settled; the other 70 of its charge is a surplus.
        invoice.Settle(HostedGateway, "tx-1", Now.AddMinutes(5), TransactionSource.GatewayPayment);
        var ledger = invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);

        ledger.AmountOut.Should().Be(30m);
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
        invoice.AmountDue.Should().Be(30m);
        invoice.PaymentsRecorded.Should().Be(70m);
    }

    /// <summary>A session holds its payment until that payment is reversed; one that never paid holds nothing.</summary>
    [Fact]
    public void HoldsGatewaySessionPayment_IsTrueUntilTheSessionIsReversed()
    {
        var invoice = PaidThroughTheGateway();

        invoice.HoldsGatewaySessionPayment(HostedGateway, Session1).Should().BeTrue();
        invoice.HoldsGatewaySessionPayment(HostedGateway, Session2).Should().BeFalse();

        invoice.ReverseGatewayPayment(HostedGateway, Session1, Now.AddHours(1), hasPendingGatewayRefund: false);

        invoice.HoldsGatewaySessionPayment(HostedGateway, Session1).Should().BeFalse();
    }
}
