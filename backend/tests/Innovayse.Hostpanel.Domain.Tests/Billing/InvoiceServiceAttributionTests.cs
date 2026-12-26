using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// Pins <see cref="Invoice.AttributeProductLineToService"/>, which links an order invoice's product line to the
/// service created after the invoice was raised.
/// </summary>
public sealed class InvoiceServiceAttributionTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a snapshot of the given product.</summary>
    /// <param name="productId">The product id.</param>
    /// <returns>The snapshot.</returns>
    private static ProductSnapshot Snapshot(int productId) => new(productId, BillingCycle.Monthly, false, null, null);

    /// <summary>Creates an order-like invoice with a product line and a line of an option without a snapshot.</summary>
    /// <returns>The invoice.</returns>
    private static Invoice OrderInvoice()
    {
        var invoice = Invoice.Create(1, Now.AddDays(14), "USD", Now);
        invoice.AddItem("Starter Hosting", 10m, 1, productSnapshot: Snapshot(7));
        invoice.AddItem("Starter Hosting - Extra: 2", 5m, 1);
        return invoice;
    }

    /// <summary>The product's line gets the service; the option line stays unlinked.</summary>
    [Fact]
    public void Attribute_LinksTheProductLineOnly()
    {
        var invoice = OrderInvoice();

        var linked = invoice.AttributeProductLineToService(7, 42);

        Assert.True(linked);
        Assert.Equal(new int?[] { 42, null }, invoice.Items.Select(i => i.ClientServiceId));
    }

    /// <summary>A second call for the same service changes nothing.</summary>
    [Fact]
    public void Attribute_IsIdempotent()
    {
        var invoice = OrderInvoice();
        invoice.AttributeProductLineToService(7, 42);

        var again = invoice.AttributeProductLineToService(7, 42);

        Assert.False(again);
        Assert.Equal(new int?[] { 42, null }, invoice.Items.Select(i => i.ClientServiceId));
    }

    /// <summary>Two services of the same product take one line each, and a line is never taken over.</summary>
    [Fact]
    public void Attribute_TwoServicesOfOneProduct_TakeOneLineEach()
    {
        var invoice = Invoice.Create(1, Now.AddDays(14), "USD", Now);
        invoice.AddItem("Starter Hosting", 10m, 1, productSnapshot: Snapshot(7));
        invoice.AddItem("Starter Hosting", 10m, 1, productSnapshot: Snapshot(7));

        Assert.True(invoice.AttributeProductLineToService(7, 1));
        Assert.True(invoice.AttributeProductLineToService(7, 2));
        Assert.False(invoice.AttributeProductLineToService(7, 3));
        Assert.Equal(new int?[] { 1, 2 }, invoice.Items.Select(i => i.ClientServiceId));
    }

    /// <summary>A product with no line on the invoice links nothing.</summary>
    [Fact]
    public void Attribute_UnknownProduct_LinksNothing()
    {
        var invoice = OrderInvoice();

        Assert.False(invoice.AttributeProductLineToService(99, 42));
        Assert.All(invoice.Items, i => Assert.Null(i.ClientServiceId));
    }
}
