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
/// Mails the invoice's client about a gateway refund that is not paid out at once: when it is started (with the amount and,
/// when the plugin gave a safe one, the link to claim it), when it is paid out, and when it ends without a payout. The events
/// are raised after the save that records the change, so a failing mail never touches the refund or the ledger.
/// </summary>
public sealed class PendingGatewayRefundNotificationHandler
{
    /// <summary>The module's data context, to seed the templates.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the invoice and the client and sends the mail.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where the client area lives, for the invoice link.</summary>
    private readonly IOptions<ClientPortalOptions> _clientPortal;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context, to seed the templates.</param>
    /// <param name="bus">Resolves the invoice and the client and sends the mail.</param>
    /// <param name="clientPortal">Where the client area lives, for the invoice link.</param>
    public PendingGatewayRefundNotificationHandler(
        IHostpanelDbContext context, IMessageBus bus, IOptions<ClientPortalOptions> clientPortal)
    {
        _context = context;
        _bus = bus;
        _clientPortal = clientPortal;
    }

    /// <summary>Mails the client that the refund is on its way.</summary>
    /// <param name="evt">The started refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public Task HandleAsync(PendingGatewayRefundCreatedEvent evt, CancellationToken ct)
    {
        return SendAsync(
            evt, evt.InvoiceId, evt.Amount, GatewayRefundClaimUrl.Acceptable(evt.ClaimUrl),
            PendingGatewayRefundTemplatesSeeder.CreatedSlug, ct);
    }

    /// <summary>Mails the client that the refund was paid out.</summary>
    /// <param name="evt">The paid-out refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public Task HandleAsync(PendingGatewayRefundCompletedEvent evt, CancellationToken ct)
    {
        return SendAsync(evt, evt.InvoiceId, evt.Amount, null, PendingGatewayRefundTemplatesSeeder.CompletedSlug, ct);
    }

    /// <summary>Mails the client that the refund ended without a payout.</summary>
    /// <param name="evt">The failed refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public Task HandleAsync(PendingGatewayRefundFailedEvent evt, CancellationToken ct)
    {
        return SendAsync(evt, evt.InvoiceId, evt.Amount, null, PendingGatewayRefundTemplatesSeeder.FailedSlug, ct);
    }

    /// <summary>Resolves the invoice's client and sends one of the three mails, keyed by the event so a replay mails once.</summary>
    /// <param name="evt">The event the mail reacts to.</param>
    /// <param name="invoiceId">The invoice the refund is for.</param>
    /// <param name="amount">The refund amount.</param>
    /// <param name="claimUrl">The claim link already checked, or <see langword="null"/> for none.</param>
    /// <param name="slug">The template to send.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    private async Task SendAsync(
        object evt, int invoiceId, decimal amount, string? claimUrl, string slug, CancellationToken ct)
    {
        // The invoice belongs to Billing: its facts come through Billing's own query, never its tables.
        var invoiceResult = await _bus.InvokeAsync<Result<InvoiceBriefDto>>(new GetInvoiceBriefQuery(invoiceId), ct);
        if (invoiceResult.IsFailure || invoiceResult.Value is not { } invoice)
        {
            return;
        }

        var client = await _bus.FindClientBriefAsync(invoice.ClientId, withEmail: true, ct);
        if (client is not { Email: { } email })
        {
            return;
        }

        await PendingGatewayRefundTemplatesSeeder.EnsureSeededAsync(_context, ct);

        var refund = new PendingRefundTemplateData(
            invoiceId, amount, invoice.Currency, claimUrl is not null, claimUrl ?? string.Empty, _clientPortal.Value.InvoiceUrl(invoiceId));
        EmailTemplateModel data = slug switch
        {
            PendingGatewayRefundTemplatesSeeder.CreatedSlug => new PendingGatewayRefundCreatedTemplateModel(refund),
            PendingGatewayRefundTemplatesSeeder.CompletedSlug => new PendingGatewayRefundCompletedTemplateModel(refund),
            _ => new PendingGatewayRefundFailedTemplateModel(refund),
        };

        await _bus.InvokeAsync(
            new SendEmailCommand(
                email,
                client.Language,
                slug,
                data,
                new ContactCopy(invoice.ClientId, ContactNotification.Invoice),
                IdempotencyKey: EmailIdempotencyKey.ForMessage(evt, slug)),
            ct);
    }
}
