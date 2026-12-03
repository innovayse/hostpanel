using System.Globalization;
using System.Net.Mail;
using Hostpanel.Sdk.Plugins.Accounting;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Clients;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Turns an invoice or a credit note, with its lines (and an invoice's transactions) loaded, into the
/// <see cref="BillingDocument"/> an accounting plugin is handed, by an event or by the paged read alike. Pure: nothing is
/// read from the database here, so the same document and party always yield the same result.
/// </summary>
/// <remarks>
/// <para>
/// The host keeps one tax rate per invoice, copied onto each line with the line's share of the rounded tax, and records
/// neither a tax name nor where the tax is due. So a taxed line carries one <see cref="BillingTaxLine"/> named
/// <see cref="TaxName"/> at the line's rate with a <see langword="null"/> jurisdiction (guessing it from the client's
/// address today could misstate where it was due when billed); a reverse-charged invoice's lines carry one zero-rate line
/// named <see cref="ReverseChargeTaxName"/> with <c>ReverseCharge</c> set; an untaxed line carries none.
/// </para>
/// <para>
/// A line priced with tax included is turned into its net amount when the invoice is raised, so every document is tax
/// exclusive (<c>TaxInclusive</c> is <see langword="false"/>). A line's unit price is stored after the client group's
/// discount; the price before it is worked back from the discount percent, to four decimals.
/// </para>
/// <para>
/// The number of an invoice is its id, as the client sees it on the invoice without the leading <c>#</c>; the number of a
/// credit note is its own. The version is the ticks of the document's <c>UpdatedAt</c> stamp, which grows with every
/// saved change of the document, its lines or its transactions. A change of the client's billing identity alone does not
/// change the version of the client's documents.
/// </para>
/// <para>
/// A reversal names the payment it takes back: the latest payment through the same gateway under the same reference,
/// recorded no later than the reversal (the host reverses a gateway payment under that payment's reference). A refund
/// carries its net and tax parts when a credit note was issued for exactly its amount; otherwise the split is unknown.
/// </para>
/// </remarks>
public static class BillingDocumentBuilder
{
    /// <summary>The name of the one tax the host charges on a line.</summary>
    public const string TaxName = "Tax";

    /// <summary>The name of the zero-rate tax line of a reverse-charged invoice, where the client accounts for the VAT.</summary>
    public const string ReverseChargeTaxName = "VAT";

    /// <summary>The decimals a unit price worked back from a discount is rounded to, as the host stores unit prices.</summary>
    private const int UnitPriceDecimals = 4;

    /// <summary>Builds the document of an invoice.</summary>
    /// <param name="invoice">The invoice, not a draft, with its items and transactions loaded.</param>
    /// <param name="party">The billing identity of the invoice's client, for the receiving plugin.</param>
    /// <param name="refundNotes">The credit note issued for each refund transaction, keyed by the transaction id; empty when none.</param>
    /// <returns>The document.</returns>
    public static BillingDocument Invoice(
        Invoice invoice, BillingParty party, IReadOnlyDictionary<int, BillingRefundNote> refundNotes)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(refundNotes);

        var transactions = invoice.Transactions.OrderBy(t => t.Date).ThenBy(t => t.Id).ToList();
        return new BillingDocument(
            BillingDocumentKind.Invoice,
            invoice.Id,
            invoice.Id.ToString(CultureInfo.InvariantCulture),
            StatusOf(invoice.Status),
            invoice.Currency,
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.PaidAt,
            TaxInclusive: false,
            invoice.SubTotal,
            invoice.Tax,
            invoice.Credit,
            invoice.Total,
            invoice.AmountPaid,
            invoice.AmountRefunded,
            invoice.Items.OrderBy(i => i.Id).Select(i => LineOf(invoice, i)).ToList(),
            party,
            RelatedInvoiceId: null,
            transactions
                .Where(t => t.Type is InvoiceTransactionType.Payment or InvoiceTransactionType.Reversal)
                .Select(t => Payment(t, invoice.Currency, ReversedPaymentOf(t, transactions)))
                .ToList(),
            transactions
                .Where(t => t.Type == InvoiceTransactionType.Refund)
                .Select(t => Refund(t, invoice.Currency, refundNotes))
                .ToList(),
            invoice.UpdatedAt.UtcTicks);
    }

    /// <summary>Builds the document of a credit note.</summary>
    /// <param name="note">The credit note, not a draft, with its items loaded.</param>
    /// <param name="party">The billing identity of the note's client, for the receiving plugin.</param>
    /// <returns>The document.</returns>
    public static BillingDocument CreditNote(CreditNote note, BillingParty party)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(party);

        var items = note.Items.OrderBy(i => i.Id).ToList();
        var taxes = ShareOut(note.Tax, items.Select(i => i.Amount).ToList(), note.SubTotal, note.Currency);
        var lines = items
            .Select((item, index) => new BillingDocumentLine(
                item.Id,
                item.Description,
                item.Quantity,
                item.UnitPrice,
                0m,
                item.Amount,
                taxes[index],
                TaxesOf(note.TaxRate, reverseCharge: false, item.Amount, taxes[index]),
                null,
                "other"))
            .ToList();

        return new BillingDocument(
            BillingDocumentKind.CreditNote,
            note.Id,
            note.Number ?? note.Id.ToString(CultureInfo.InvariantCulture),
            StatusOf(note.Status),
            note.Currency,
            note.IssuedAt ?? note.CreatedAt,
            DueAt: null,
            PaidAt: null,
            TaxInclusive: false,
            note.SubTotal,
            note.Tax,
            0m,
            note.Total,
            0m,
            0m,
            lines,
            party,
            note.InvoiceId,
            [],
            [],
            note.UpdatedAt.UtcTicks);
    }

    /// <summary>
    /// Builds the billing identity of a client: the name it is billed under, its company, billing e-mail, tax id and address.
    /// Nothing else of the client is read.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="clientRef">The receiving plugin's own reference to the client.</param>
    /// <param name="email">The client's billing e-mail address, or <see langword="null"/> when unknown.</param>
    /// <returns>The party.</returns>
    public static BillingParty Party(Client client, string clientRef, string? email)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientRef);

        var company = Blank(client.CompanyName);
        var person = $"{client.FirstName} {client.LastName}".Trim();
        var address = new BillingAddress(
            Blank(client.Street),
            Blank(client.Address2),
            Blank(client.City),
            Blank(client.State),
            Blank(client.PostCode),
            Blank(client.Country)?.ToUpperInvariant());
        var hasAddress = address.Line1 is not null || address.Line2 is not null || address.City is not null
            || address.Region is not null || address.PostalCode is not null || address.CountryCode is not null;

        return new BillingParty(
            client.Id,
            clientRef,
            company ?? (person.Length > 0 ? person : client.Id.ToString(CultureInfo.InvariantCulture)),
            company,
            Blank(email),
            Blank(client.TaxId),
            hasAddress ? address : null);
    }

    /// <summary>Builds the entry of a payment or a reversal.</summary>
    /// <param name="transaction">A transaction of type Payment or Reversal.</param>
    /// <param name="currency">The invoice's currency.</param>
    /// <param name="reversedPaymentId">For a reversal, the payment it takes back when known; otherwise <see langword="null"/>.</param>
    /// <returns>The entry.</returns>
    public static BillingPayment Payment(InvoiceTransaction transaction, string currency, int? reversedPaymentId = null)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        return new BillingPayment(
            transaction.Id,
            transaction.Amount,
            currency,
            transaction.Date,
            MethodOf(transaction.Gateway),
            transaction.Fees,
            Blank(transaction.TransactionId),
            transaction.Type == InvoiceTransactionType.Reversal,
            transaction.Type == InvoiceTransactionType.Reversal ? reversedPaymentId : null);
    }

    /// <summary>
    /// The payment a reversal takes back: the latest payment through the same gateway under the same non-blank reference,
    /// recorded no later than the reversal.
    /// </summary>
    /// <param name="transaction">Any transaction of the invoice.</param>
    /// <param name="transactions">Every transaction of the invoice.</param>
    /// <returns>The payment's id, or <see langword="null"/> for a non-reversal or when no payment matches.</returns>
    public static int? ReversedPaymentOf(InvoiceTransaction transaction, IEnumerable<InvoiceTransaction> transactions)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(transactions);

        if (transaction.Type != InvoiceTransactionType.Reversal || string.IsNullOrWhiteSpace(transaction.TransactionId))
        {
            return null;
        }

        return transactions
            .Where(t => t.Type == InvoiceTransactionType.Payment
                && t.Gateway == transaction.Gateway
                && t.TransactionId == transaction.TransactionId
                && (t.Date < transaction.Date || (t.Date == transaction.Date && t.Id < transaction.Id)))
            .OrderBy(t => t.Date)
            .ThenBy(t => t.Id)
            .Select(t => (int?)t.Id)
            .LastOrDefault();
    }

    /// <summary>
    /// The e-mail address a client is billed at: its billing contact when that is a plain e-mail address, otherwise the
    /// owner's sign-in address. A billing contact that is a name or a note is not an address and is never sent.
    /// </summary>
    /// <param name="billingContact">The client's billing contact, or <see langword="null"/>.</param>
    /// <param name="ownerEmail">The sign-in e-mail of the client's owner, or <see langword="null"/> when unknown.</param>
    /// <returns>The address, or <see langword="null"/> when neither is known.</returns>
    public static string? BillingEmailOf(string? billingContact, string? ownerEmail)
    {
        var contact = Blank(billingContact);
        if (contact is not null
            && MailAddress.TryCreate(contact, out var address)
            && string.Equals(address.Address, contact, StringComparison.Ordinal))
        {
            return contact;
        }

        return Blank(ownerEmail);
    }

    /// <summary>Builds the entry of one refund: its own amount and date, never the running total.</summary>
    /// <param name="transaction">A transaction of type Refund.</param>
    /// <param name="currency">The invoice's currency.</param>
    /// <param name="refundNotes">The credit note issued for each refund transaction, keyed by the transaction id.</param>
    /// <returns>The entry; its net and tax parts are set only when the note is for exactly the refunded amount.</returns>
    public static BillingRefund Refund(
        InvoiceTransaction transaction, string currency, IReadOnlyDictionary<int, BillingRefundNote> refundNotes)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(refundNotes);

        var note = refundNotes.TryGetValue(transaction.Id, out var found) ? found : null;
        var split = note is not null && note.Total == transaction.Amount;
        return new BillingRefund(
            transaction.Id,
            transaction.Amount,
            currency,
            transaction.Date,
            MethodOf(transaction.Gateway),
            Blank(transaction.TransactionId),
            note?.CreditNoteId,
            split ? note!.SubTotal : null,
            split ? note!.Tax : null);
    }

    /// <summary>
    /// The stable method id of a transaction's gateway: <c>credit</c>, <c>bankTransfer</c> or <c>manual</c> for the host's
    /// own methods, otherwise the gateway as recorded (a payment plugin's module id).
    /// </summary>
    /// <param name="gateway">The gateway recorded on the transaction.</param>
    /// <returns>The method id.</returns>
    public static string MethodOf(string? gateway)
    {
        return gateway switch
        {
            null or "" => "manual",
            PaymentMethodNames.CreditBalance => "credit",
            PaymentMethodNames.BankTransfer => "bankTransfer",
            PaymentMethodNames.Manual or PaymentMethodNames.NoCharge => "manual",
            _ => gateway,
        };
    }

    /// <summary>Maps an invoice status to the coarser accounting state.</summary>
    /// <param name="status">The invoice status.</param>
    /// <returns>The accounting state.</returns>
    public static BillingDocumentStatus StatusOf(InvoiceStatus status)
    {
        return status switch
        {
            InvoiceStatus.Paid => BillingDocumentStatus.Settled,
            InvoiceStatus.PartiallyRefunded => BillingDocumentStatus.PartiallyRefunded,
            InvoiceStatus.Refunded => BillingDocumentStatus.Refunded,
            InvoiceStatus.Cancelled => BillingDocumentStatus.Voided,
            _ => BillingDocumentStatus.Open,
        };
    }

    /// <summary>Maps a credit note status to the coarser accounting state.</summary>
    /// <param name="status">The credit note status.</param>
    /// <returns>The accounting state.</returns>
    public static BillingDocumentStatus StatusOf(CreditNoteStatus status)
    {
        return status switch
        {
            CreditNoteStatus.Applied => BillingDocumentStatus.Settled,
            CreditNoteStatus.Voided => BillingDocumentStatus.Voided,
            _ => BillingDocumentStatus.Open,
        };
    }

    /// <summary>Builds one invoice line.</summary>
    /// <param name="invoice">The invoice the line is on.</param>
    /// <param name="item">The line.</param>
    /// <returns>The document line.</returns>
    private static BillingDocumentLine LineOf(Invoice invoice, InvoiceItem item)
    {
        var listPrice = item.DiscountPercent is > 0m and < 100m
            ? Math.Round(item.UnitPrice * 100m / (100m - item.DiscountPercent), UnitPriceDecimals, MidpointRounding.AwayFromZero)
            : item.UnitPrice;

        return new BillingDocumentLine(
            item.Id,
            item.Description,
            item.Quantity,
            listPrice,
            item.DiscountPercent,
            item.Amount,
            item.TaxAmount,
            TaxesOf(item.TaxRate, invoice.ReverseCharge, item.Amount, item.TaxAmount),
            item.ProductSnapshot?.ProductId,
            ItemTypeOf(invoice, item));
    }

    /// <summary>The tax lines of one document line; see the remarks of <see cref="BillingDocumentBuilder"/>.</summary>
    /// <param name="rate">The line's tax rate in percent.</param>
    /// <param name="reverseCharge">Whether the document is under the reverse charge.</param>
    /// <param name="taxable">The line's net amount.</param>
    /// <param name="amount">The line's tax.</param>
    /// <returns>The tax lines; empty for an untaxed line.</returns>
    private static IReadOnlyList<BillingTaxLine> TaxesOf(decimal rate, bool reverseCharge, decimal taxable, decimal amount)
    {
        if (reverseCharge)
        {
            return [new BillingTaxLine(ReverseChargeTaxName, 0m, null, taxable, 0m, true)];
        }

        if (rate <= 0m && amount == 0m)
        {
            return [];
        }

        return [new BillingTaxLine(TaxName, rate, null, taxable, amount, false)];
    }

    /// <summary>The short word for what an invoice line is.</summary>
    /// <param name="invoice">The invoice the line is on.</param>
    /// <param name="item">The line.</param>
    /// <returns><c>credit</c>, <c>domain</c>, <c>service</c> or <c>other</c>.</returns>
    private static string ItemTypeOf(Invoice invoice, InvoiceItem item)
    {
        if (invoice.IsCreditTopUp)
        {
            return "credit";
        }

        if (item.RegisteredDomainId is not null)
        {
            return "domain";
        }

        return item.ClientServiceId is not null || item.ProductSnapshot is not null ? "service" : "other";
    }

    /// <summary>
    /// Shares a rounded tax total over lines in proportion to their amounts, the last line taking the rounding rest, so the
    /// shares add up to the total exactly.
    /// </summary>
    /// <param name="total">The tax total.</param>
    /// <param name="amounts">The line amounts.</param>
    /// <param name="subTotal">The sum of the line amounts.</param>
    /// <param name="currency">The document's currency, whose minor unit each share is rounded to.</param>
    /// <returns>One share per line, in line order.</returns>
    private static IReadOnlyList<decimal> ShareOut(decimal total, IReadOnlyList<decimal> amounts, decimal subTotal, string currency)
    {
        var shares = new decimal[amounts.Count];
        if (amounts.Count == 0 || subTotal == 0m || total == 0m)
        {
            return shares;
        }

        var given = 0m;
        for (var i = 0; i < amounts.Count - 1; i++)
        {
            shares[i] = CurrencyCode.RoundToMinorUnits(total * amounts[i] / subTotal, currency);
            given += shares[i];
        }

        shares[^1] = total - given;
        return shares;
    }

    /// <summary>Turns a blank text into <see langword="null"/> and trims the rest.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The trimmed text, or <see langword="null"/>.</returns>
    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
