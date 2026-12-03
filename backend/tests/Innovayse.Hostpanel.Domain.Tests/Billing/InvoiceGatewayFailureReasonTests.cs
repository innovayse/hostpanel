using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>Unit tests for the reason a gateway session failed (<see cref="Invoice.GatewayFailureReason"/>).</summary>
public sealed class InvoiceGatewayFailureReasonTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a USD invoice of one line at 100, with a gateway session open on it.</summary>
    /// <returns>The unpaid invoice.</returns>
    private static Invoice WithSession()
    {
        var invoice = Invoice.Create(clientId: 1, dueDate: Now.AddDays(7), currency: "USD", issuedAt: Now);
        invoice.AddItem("Hosting Plan", unitPrice: 100m, quantity: 1);
        invoice.SetGatewaySession("bank-gateway", "order-1", Now);
        return invoice;
    }

    /// <summary>A session that has not failed has no reason.</summary>
    [Fact]
    public void GatewayFailureReason_IsUnsetByDefault()
    {
        WithSession().GatewayFailureReason.Should().BeNull();
    }

    /// <summary>Recording a reason keeps it.</summary>
    [Fact]
    public void RecordGatewayFailure_KeepsTheReason()
    {
        var invoice = WithSession();

        invoice.RecordGatewayFailure(GatewayFailureReason.InsufficientFunds);

        invoice.GatewayFailureReason.Should().Be(GatewayFailureReason.InsufficientFunds);
    }

    /// <summary>A later answer without a reason does not erase the one recorded; a later reason replaces it.</summary>
    [Fact]
    public void RecordGatewayFailure_NullKeepsTheEarlierReasonAndANewOneReplacesIt()
    {
        var invoice = WithSession();
        invoice.RecordGatewayFailure(GatewayFailureReason.AuthenticationFailed);

        invoice.RecordGatewayFailure(null);
        invoice.GatewayFailureReason.Should().Be(GatewayFailureReason.AuthenticationFailed);

        invoice.RecordGatewayFailure(GatewayFailureReason.ExpiredPaymentMethod);
        invoice.GatewayFailureReason.Should().Be(GatewayFailureReason.ExpiredPaymentMethod);
    }

    /// <summary>A new session starts without the reason of the one it replaces.</summary>
    [Fact]
    public void SetGatewaySession_ClearsTheReason()
    {
        var invoice = WithSession();
        invoice.RecordGatewayFailure(GatewayFailureReason.Declined);

        invoice.SetGatewaySession("bank-gateway", "order-2", Now.AddMinutes(5));

        invoice.GatewayFailureReason.Should().BeNull();
    }
}
