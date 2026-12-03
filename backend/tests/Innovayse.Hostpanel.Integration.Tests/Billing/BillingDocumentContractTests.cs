using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Application.Billing.Common;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// Pure rules of the accounting sync contract: which address a client is billed at, and that a page cursor is bound to
/// its client filter as well as its kind and <c>ChangedSince</c>.
/// </summary>
public sealed class BillingDocumentContractTests
{
    /// <summary>The billing contact is used when it is a plain e-mail address; otherwise the owner's address is.</summary>
    /// <param name="contact">The client's billing contact.</param>
    /// <param name="owner">The owner's sign-in e-mail.</param>
    /// <param name="expected">The billing e-mail.</param>
    [Theory]
    [InlineData("billing@example.test", "owner@example.test", "billing@example.test")]
    [InlineData("  billing@example.test ", "owner@example.test", "billing@example.test")]
    [InlineData("Accounts department", "owner@example.test", "owner@example.test")]
    [InlineData("Jane <jane@example.test>", "owner@example.test", "owner@example.test")]
    [InlineData(null, "owner@example.test", "owner@example.test")]
    [InlineData("", null, null)]
    public void BillingEmail_PrefersAnAddressBillingContact(string? contact, string? owner, string? expected)
    {
        BillingDocumentBuilder.BillingEmailOf(contact, owner).Should().Be(expected);
    }

    /// <summary>A cursor of one client's page is refused under another client or under no client filter.</summary>
    [Fact]
    public void Cursor_IsBoundToItsClientFilter()
    {
        var query = new BillingDocumentQuery(BillingDocumentKind.Invoice, ClientId: 7);
        var cursor = BillingDocumentCursor.Create(query, 42);

        BillingDocumentCursor.Parse(query with { Cursor = cursor }).Should().Be(42);
        FluentActions.Invoking(() => BillingDocumentCursor.Parse(query with { Cursor = cursor, ClientId = 8 }))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => BillingDocumentCursor.Parse(query with { Cursor = cursor, ClientId = null }))
            .Should().Throw<ArgumentException>();
    }
}
