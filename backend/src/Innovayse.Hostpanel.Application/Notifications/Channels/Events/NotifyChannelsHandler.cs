using System.Globalization;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Domains.Events;
using Innovayse.Hostpanel.Domain.Orders.Events;
using Innovayse.Hostpanel.Domain.Services.Events;
using Innovayse.Hostpanel.Domain.Support.Events;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Events;

/// <summary>
/// Turns the domain events staff can be told about into <see cref="ChannelNotice"/>s for the notification channels. The
/// events arrive through Wolverine's durable outbox, so each is handled at least once; the notice's natural key makes a
/// second handling write nothing. A record that is gone by the time the event is handled (the demo reset reuses ids)
/// is not announced.
/// </summary>
public sealed class NotifyChannelsHandler
{
    /// <summary>The data context the records are read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the rows the event owes the channels.</summary>
    private readonly NotificationOutbox _outbox;

    /// <summary>Initializes a new instance of the <see cref="NotifyChannelsHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="outbox">Writes the rows the event owes the channels.</param>
    public NotifyChannelsHandler(IHostpanelDbContext context, NotificationOutbox outbox)
    {
        _context = context;
        _outbox = outbox;
    }

    /// <summary>A client placed an order.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(OrderCreatedEvent evt, CancellationToken ct)
    {
        var number = await _context.Orders.AsNoTracking()
            .Where(o => o.Id == evt.OrderId && o.ClientId == evt.ClientId)
            .Select(o => o.OrderNumber)
            .FirstOrDefaultAsync(ct);
        if (number is null)
        {
            return;
        }

        await _outbox.EnqueueAsync(
            new ChannelNotice(NotificationEventKinds.OrderCreated, Id(evt.OrderId), [number], number, $"/orders/{Id(evt.OrderId)}", evt.OccurredAt),
            ct);
    }

    /// <summary>A payment was recorded; announced once per invoice, when the invoice is paid in full.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(PaymentReceivedEvent evt, CancellationToken ct)
    {
        var paid = await _context.Invoices.AsNoTracking()
            .AnyAsync(i => i.Id == evt.InvoiceId && i.ClientId == evt.ClientId && i.Status == InvoiceStatus.Paid, ct);
        if (!paid)
        {
            return;
        }

        var id = Id(evt.InvoiceId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(NotificationEventKinds.InvoicePaid, id, [id], id, $"/billing/invoices/{id}/view", evt.OccurredAt),
            ct);
        await _outbox.EnqueueForClientAsync(
            new ClientChannelNotice(NotificationEventKinds.InvoicePaid, id, evt.ClientId, [id], id, evt.OccurredAt), ct);
    }

    /// <summary>An invoice became overdue.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(InvoiceOverdueEvent evt, CancellationToken ct)
    {
        if (!await _context.Invoices.AsNoTracking().AnyAsync(i => i.Id == evt.InvoiceId && i.ClientId == evt.ClientId, ct))
        {
            return;
        }

        var id = Id(evt.InvoiceId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(NotificationEventKinds.InvoiceOverdue, id, [id], id, $"/billing/invoices/{id}/view", evt.OccurredAt),
            ct);
        await _outbox.EnqueueForClientAsync(
            new ClientChannelNotice(NotificationEventKinds.InvoiceOverdue, id, evt.ClientId, [id], id, evt.OccurredAt), ct);
    }

    /// <summary>A client opened a ticket.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(TicketCreatedEvent evt, CancellationToken ct)
    {
        var subject = await _context.Tickets.AsNoTracking()
            .Where(t => t.Id == evt.TicketId && t.ClientId == evt.ClientId)
            .Select(t => t.Subject)
            .FirstOrDefaultAsync(ct);
        if (subject is null)
        {
            return;
        }

        var id = Id(evt.TicketId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(NotificationEventKinds.TicketOpened, id, [id, subject], id, $"/support/tickets/{id}", evt.OccurredAt),
            ct);
    }

    /// <summary>A ticket got a reply: a client's reply is announced to staff, a staff reply to the client who owns the ticket.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(TicketRepliedEvent evt, CancellationToken ct)
    {
        var clientId = await _context.Tickets.AsNoTracking()
            .Where(t => t.Id == evt.TicketId)
            .Select(t => (int?)t.ClientId)
            .FirstOrDefaultAsync(ct);
        if (clientId is null)
        {
            return;
        }

        var id = Id(evt.TicketId);
        if (evt.IsStaffReply)
        {
            await _outbox.EnqueueForClientAsync(
                new ClientChannelNotice(
                    NotificationEventKinds.TicketStaffReplied, id + ":" + Ticks(evt.OccurredAt), clientId.Value, [id], id, evt.OccurredAt),
                ct);

            return;
        }

        await _outbox.EnqueueAsync(
            new ChannelNotice(
                NotificationEventKinds.TicketClientReplied,
                id + ":" + Ticks(evt.OccurredAt),
                [id],
                id,
                $"/support/tickets/{id}",
                evt.OccurredAt),
            ct);
    }

    /// <summary>A client's service was suspended.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(ClientServiceSuspendedEvent evt, CancellationToken ct)
    {
        var id = Id(evt.ServiceId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(
                NotificationEventKinds.ServiceSuspended,
                id + ":" + Ticks(evt.OccurredAt),
                [id],
                id,
                $"/clients/{Id(evt.ClientId)}/services/{id}",
                evt.OccurredAt),
            ct);
        await _outbox.EnqueueForClientAsync(
            new ClientChannelNotice(
                NotificationEventKinds.ServiceSuspended, id + ":" + Ticks(evt.OccurredAt), evt.ClientId, [id], id, evt.OccurredAt),
            ct);
    }

    /// <summary>Creating a client's service on its server failed and needs staff; told once per service and failure code.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(ServiceProvisioningFailedEvent evt, CancellationToken ct)
    {
        var id = Id(evt.ServiceId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(
                NotificationEventKinds.ServiceProvisioningFailed,
                id + ":" + evt.ErrorCode,
                [id, evt.ErrorCode],
                id,
                $"/clients/{Id(evt.ClientId)}/services/{id}",
                evt.OccurredAt),
            ct);
    }

    /// <summary>Registering a domain failed.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public async Task HandleAsync(DomainRegistrationFailedEvent evt, CancellationToken ct)
    {
        var invoice = Id(evt.InvoiceId);
        await _outbox.EnqueueAsync(
            new ChannelNotice(
                NotificationEventKinds.DomainRegistrationFailed,
                evt.DomainName + ":" + invoice + ":" + Ticks(evt.OccurredAt),
                [evt.DomainName],
                evt.DomainName,
                $"/billing/invoices/{invoice}/view",
                evt.OccurredAt),
            ct);
    }

    /// <summary>Writes an id in the invariant culture.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The id as text.</returns>
    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Writes a moment as UTC ticks, part of the natural key of an event that can happen more than once.</summary>
    /// <param name="at">The moment.</param>
    /// <returns>The ticks as text.</returns>
    private static string Ticks(DateTimeOffset at) => at.UtcTicks.ToString(CultureInfo.InvariantCulture);
}
