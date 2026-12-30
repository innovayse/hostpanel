using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Identity;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// <see cref="FulfilmentContextBuilder"/>: what a fulfilment plugin is handed for an invoice. The builder is
/// pure, so these cases build the invoice in memory and read the contexts back.
/// </summary>
public sealed class FulfilmentContextBuilderTests
{
    /// <summary>A client linked to an account in another system.</summary>
    private static readonly ExternalAccount Account = new("crm", "acc-7", null, null);

    /// <summary>The receiving plugin's reference to the invoice's client, as the caller computed it.</summary>
    private const string ClientRef = "ref-of-client-5";

    /// <summary>Builds an unsaved invoice that is neither paid, refunded nor lapsed.</summary>
    /// <returns>The invoice.</returns>
    private static Invoice OpenInvoice() => Invoice.Create(5, TestMoments.Seeded.AddDays(1), "USD", TestMoments.Seeded);

    /// <summary>Only the lines that carry a product snapshot are handed over, with the invoice currency and the snapshot values.</summary>
    [Fact]
    public void Lines_AreTheSnapshotLinesInTheInvoiceCurrency()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var lines = FulfilmentContextBuilder.Lines(invoice);

        var line = lines.Should().ContainSingle().Subject;
        line.ProductId.Should().Be(42);
        line.Sku.Should().Be(FulfilmentInvoiceSeeds.Sku);
        line.Metadata.Should().Be(FulfilmentInvoiceSeeds.Metadata);
        line.Quantity.Should().Be(2);
        line.Amount.Should().Be(20m);
        line.Currency.Should().Be(FulfilmentInvoiceSeeds.Currency);
        line.BillingCycle.Should().Be(PluginBillingCycle.Annual);
    }

    /// <summary>The snapshot decides the line: a monthly snapshot is handed over as monthly, with no SKU when it had none.</summary>
    [Fact]
    public void Lines_NameTheCycleOfTheSnapshot()
    {
        var invoice = OpenInvoice();
        invoice.AddItem("Hosting", 3m, 1, null, new ProductSnapshot(9, BillingCycle.Monthly, true, null, null));

        var line = FulfilmentContextBuilder.Lines(invoice).Single();

        line.BillingCycle.Should().Be(PluginBillingCycle.Monthly);
        line.Sku.Should().BeNull();
        line.Metadata.Should().BeNull();
        line.Currency.Should().Be("USD");
    }

    /// <summary>
    /// Every host cycle is handed over as the plugin contract's own cycle of the same name, never as a number or null.
    /// </summary>
    /// <param name="cycle">The cycle on the product snapshot.</param>
    /// <param name="expected">The cycle the plugin contract carries.</param>
    [Theory]
    [InlineData(BillingCycle.Monthly, PluginBillingCycle.Monthly)]
    [InlineData(BillingCycle.Annual, PluginBillingCycle.Annual)]
    [InlineData(BillingCycle.Quarterly, PluginBillingCycle.Quarterly)]
    [InlineData(BillingCycle.SemiAnnual, PluginBillingCycle.SemiAnnual)]
    [InlineData(BillingCycle.Biennial, PluginBillingCycle.Biennial)]
    public void Lines_EveryCycle_IsHandedOverAsThePluginCycleOfTheSameName(BillingCycle cycle, PluginBillingCycle expected)
    {
        var invoice = OpenInvoice();
        invoice.AddItem("Hosting", 3m, 1, null, new ProductSnapshot(9, cycle, true, null, null));

        FulfilmentContextBuilder.Lines(invoice).Single().BillingCycle.Should().Be(expected);
    }

    /// <summary>A cycle the host does not define is refused, never handed over as a number the plugin contract cannot read.</summary>
    [Fact]
    public void Lines_AnUndefinedCycle_Throws()
    {
        var invoice = OpenInvoice();
        invoice.AddItem("Hosting", 3m, 1, null, new ProductSnapshot(9, (BillingCycle)999, true, null, null));

        var build = () => FulfilmentContextBuilder.Lines(invoice);

        build.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>The paid context carries the invoice, the client, the account, the payment reference and time.</summary>
    [Fact]
    public void Paid_CarriesThePaymentOfTheInvoice()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var context = FulfilmentContextBuilder.Paid(invoice, ClientRef, Account);

        context.InvoiceId.Should().Be(invoice.Id);
        context.ClientId.Should().Be(5);
        context.ClientRef.Should().Be(ClientRef);
        context.Account.Should().Be(Account);
        context.TransactionReference.Should().Be(FulfilmentInvoiceSeeds.PaymentReference);
        context.PaidAt.Should().Be(TestMoments.Seeded);
        context.Lines.Should().HaveCount(1);
    }

    /// <summary>An invoice that is not paid has nothing to tell a plugin about.</summary>
    [Fact]
    public void Paid_OfAnUnpaidInvoice_Throws()
    {
        var act = () => FulfilmentContextBuilder.Paid(OpenInvoice(), ClientRef, null);

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>The refunded context carries everything refunded so far, the invoice currency and the latest refund.</summary>
    [Fact]
    public void Refunded_CarriesTheRefundInTheInvoiceCurrency()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var context = FulfilmentContextBuilder.Refunded(invoice, ClientRef, null);

        context.Account.Should().BeNull();
        context.ClientRef.Should().Be(ClientRef);
        context.RefundedAmount.Should().Be(FulfilmentInvoiceSeeds.RefundedAmount);
        context.Currency.Should().Be(FulfilmentInvoiceSeeds.Currency);
        context.TransactionReference.Should().Be(FulfilmentInvoiceSeeds.RefundReference);
        context.RefundedAt.Should().Be(TestMoments.Seeded);
    }

    /// <summary>Applied account credit is told apart from the total, which is without it, to the refund and the advice alike.</summary>
    [Fact]
    public void AccountCredit_IsHandedOverBesideTheTotalItLowered()
    {
        var invoice = OpenInvoice();
        invoice.AddItem("Credits", 50m, 1, null, new ProductSnapshot(9, BillingCycle.Monthly, true, null, null));
        invoice.ApplyCredit(40m);
        invoice.Settle("manual", "pay", TestMoments.Seeded, TransactionSource.Manual);
        invoice.AddRefund(TestMoments.Seeded, "manual", "r-1", 5m, 0m, null, false, TransactionSource.Manual);

        var refunded = FulfilmentContextBuilder.Refunded(invoice, ClientRef, null);
        var advice = FulfilmentContextBuilder.RefundAdvice(invoice, ClientRef, null, 5m, 5m);

        refunded.InvoiceTotal.Should().Be(10m);
        refunded.AccountCredit.Should().Be(40m);
        advice.InvoiceTotal.Should().Be(10m);
        advice.AccountCredit.Should().Be(40m);
    }

    /// <summary>The invoice total is the gross of everything on it, tax and lines that charge no product included.</summary>
    [Fact]
    public void Refunded_OfATaxedInvoiceWithADomainLine_CarriesItsGrossTotal()
    {
        var invoice = OpenInvoice();
        invoice.AddItem("Credits", 20m, 1, null, new ProductSnapshot(9, BillingCycle.Monthly, true, null, null));
        invoice.AddItem("example.com registration", 12m, 1);
        invoice.ApplyTaxRate(20m);
        invoice.Settle("manual", "pay", TestMoments.Seeded, TransactionSource.Manual);
        invoice.AddRefund(TestMoments.Seeded, "manual", "r-1", 30m, 0m, null, false, TransactionSource.Manual);

        var context = FulfilmentContextBuilder.Refunded(invoice, ClientRef, null);

        context.InvoiceTotal.Should().Be(38.4m);
        context.RefundedAmount.Should().Be(30m);
        context.Lines.Should().ContainSingle().Which.Amount.Should().Be(20m);
    }

    /// <summary>An invoice with no refund has nothing to tell a plugin about.</summary>
    [Fact]
    public void Refunded_OfAnInvoiceWithoutRefund_Throws()
    {
        var act = () => FulfilmentContextBuilder.Refunded(OpenInvoice(), ClientRef, null);

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>The lapsed context carries the due date and the moment the invoice lapsed.</summary>
    [Fact]
    public void Lapsed_CarriesTheDueDateAndTheLapse()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var context = FulfilmentContextBuilder.Lapsed(invoice, ClientRef, Account);

        context.DueDate.Should().Be(TestMoments.Seeded.AddDays(-1));
        context.LapsedAt.Should().Be(TestMoments.Seeded);
        context.Account.Should().Be(Account);
        context.ClientRef.Should().Be(ClientRef);
    }

    /// <summary>An invoice that has not lapsed has nothing to tell a plugin about.</summary>
    [Fact]
    public void Lapsed_OfAnInvoiceThatDidNotLapse_Throws()
    {
        var act = () => FulfilmentContextBuilder.Lapsed(OpenInvoice(), ClientRef, null);

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// The refund advice context carries the asked plugin's reference, the amount asked for, the invoice currency
    /// and the product lines.
    /// </summary>
    [Fact]
    public void RefundAdvice_CarriesTheReferenceTheRequestAndTheLines()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var context = FulfilmentContextBuilder.RefundAdvice(invoice, ClientRef, Account, 7m, 3m);

        context.InvoiceId.Should().Be(invoice.Id);
        context.ClientId.Should().Be(5);
        context.ClientRef.Should().Be(ClientRef);
        context.Account.Should().Be(Account);
        context.RequestedAmount.Should().Be(7m);
        context.AmountRefunded.Should().Be(3m);
        context.InvoiceTotal.Should().Be(invoice.Total);
        context.TaxRate.Should().Be(invoice.TaxRate);
        context.Language.Should().Be(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        context.Currency.Should().Be(FulfilmentInvoiceSeeds.Currency);
        context.Lines.Should().ContainSingle();
    }

    /// <summary>
    /// The builder hands over exactly the reference it is given, so the contexts built from one invoice for two
    /// plugins differ in the reference and in nothing else.
    /// </summary>
    [Fact]
    public void Paid_ForTwoReferences_DiffersOnlyInTheReference()
    {
        var invoice = FulfilmentInvoiceSeeds.Build(5, TestMoments.Seeded);

        var first = FulfilmentContextBuilder.Paid(invoice, "ref-a", Account);
        var second = FulfilmentContextBuilder.Paid(invoice, "ref-b", Account);

        first.ClientRef.Should().Be("ref-a");
        second.ClientRef.Should().Be("ref-b");
        second.Should().BeEquivalentTo(first, options => options.Excluding(c => c.ClientRef));
    }
}
