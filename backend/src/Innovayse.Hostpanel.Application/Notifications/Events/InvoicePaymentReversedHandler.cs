using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Queries.GetInvoiceBrief;
using Innovayse.Hostpanel.Application.Clients.Common.Enums;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Commands.SendEmail;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Events;

/// <summary>
/// Handles <see cref="GatewayPaymentReversedEvent"/> by mailing the client that the invoice is unpaid again, with the
/// invoice link to pay it, when the host reversed the payment and reopened the invoice
/// (<see cref="GatewayPaymentReversedEvent.InvoiceReopened"/>). When nothing on the invoice changed only staff are told.
/// </summary>
public sealed class InvoicePaymentReversedHandler
{
    /// <summary>The module's data context, to seed the template.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the invoice and the client and sends the mail.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where the client area lives, for the invoice link.</summary>
    private readonly IOptions<ClientPortalOptions> _clientPortal;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context, to seed the template.</param>
    /// <param name="bus">Resolves the invoice and the client and sends the mail.</param>
    /// <param name="clientPortal">Where the client area lives, for the invoice link.</param>
    public InvoicePaymentReversedHandler(IHostpanelDbContext context, IMessageBus bus, IOptions<ClientPortalOptions> clientPortal)
    {
        _context = context;
        _bus = bus;
        _clientPortal = clientPortal;
    }

    /// <summary>Mails the client that the invoice was reopened.</summary>
    /// <param name="evt">The reversed payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public async Task HandleAsync(GatewayPaymentReversedEvent evt, CancellationToken ct)
    {
        if (!evt.InvoiceReopened)
        {
            return;
        }

        // The invoice belongs to Billing: its facts come through Billing's own query, never its tables.
        var invoiceResult = await _bus.InvokeAsync<Result<InvoiceBriefDto>>(new GetInvoiceBriefQuery(evt.InvoiceId), ct);
        var client = await _bus.FindClientBriefAsync(evt.ClientId, withEmail: true, ct);
        if (invoiceResult.IsFailure || invoiceResult.Value is not { } invoice || client is not { Email: { } email })
        {
            return;
        }

        await InvoicePaymentReversedTemplatesSeeder.EnsureSeededAsync(_context, ct);

        var data = new InvoicePaymentReversedTemplateModel(new ReopenedInvoiceTemplateData(
            invoice.Id,
            invoice.AmountDue,
            invoice.Currency,
            _clientPortal.Value.InvoiceUrl(invoice.Id)));

        // Keyed by the event, so a replay mails once; the host raises it once per reversed session.
        await _bus.InvokeAsync(
            new SendEmailCommand(
                email,
                client.Language,
                InvoicePaymentReversedTemplatesSeeder.Slug,
                data,
                new ContactCopy(evt.ClientId, ContactNotification.Invoice),
                IdempotencyKey: EmailIdempotencyKey.ForMessage(evt, InvoicePaymentReversedTemplatesSeeder.Slug)),
            ct);
    }
}
