using Innovayse.Hostpanel.Application.Clients.Common;

namespace Innovayse.Hostpanel.Application.Orders.Commands.UpdateMyInvoicePayer;

/// <summary>Command to correct who pays for the order behind one of the calling client's own invoices.</summary>
/// <remarks>
/// Carries an invoice id but no client id: which account the invoice must belong to is resolved inside
/// the handler from the credential, so the scoping cannot be separated from the message.
/// </remarks>
/// <param name="InvoiceId">Primary key of the invoice, which must belong to the caller.</param>
/// <param name="Payer">The person who pays; need not be the owner of the account.</param>
public sealed record UpdateMyInvoicePayerCommand(int InvoiceId, ContactPersonDto Payer);
