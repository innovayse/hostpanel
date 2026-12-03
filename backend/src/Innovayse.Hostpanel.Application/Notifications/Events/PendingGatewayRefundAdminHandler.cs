using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Commands.SendEmail;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Events;

/// <summary>
/// Mails staff about a gateway refund that will not settle on its own: one the gateway paid out but the invoice refused to
/// record (<see cref="PendingGatewayRefundNeedsAttentionEvent"/>), and one still waiting for its payout after an unusual time
/// (<see cref="PendingGatewayRefundOverdueEvent"/>). The events are raised after the save that records the change, so a
/// failing mail never touches the refund, and each mail is keyed by its event so a replay mails once.
/// </summary>
public sealed class PendingGatewayRefundAdminHandler
{
    /// <summary>Sends the mail.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where staff mail goes.</summary>
    private readonly IOptions<NotificationOptions> _settings;

    /// <summary>For seeding the templates.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Names the missing setting when no staff address is configured.</summary>
    private readonly ILogger<PendingGatewayRefundAdminHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">Sends the mail.</param>
    /// <param name="settings">Where staff mail goes.</param>
    /// <param name="context">For seeding the templates.</param>
    /// <param name="logger">Names the missing setting when no staff address is configured.</param>
    public PendingGatewayRefundAdminHandler(
        IMessageBus bus,
        IOptions<NotificationOptions> settings,
        IHostpanelDbContext context,
        ILogger<PendingGatewayRefundAdminHandler> logger)
    {
        _bus = bus;
        _settings = settings;
        _context = context;
        _logger = logger;
    }

    /// <summary>Mails staff that a paid-out refund needs to be resolved by hand.</summary>
    /// <param name="evt">The refund that needs attention.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task HandleAsync(PendingGatewayRefundNeedsAttentionEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);

        return SendAsync(
            evt,
            evt.InvoiceId,
            StaffAlertTemplatesSeeder.PendingGatewayRefundAttentionSlug,
            new PendingGatewayRefundAttentionAdminTemplateModel(
                new InvoiceRefTemplateData(evt.InvoiceId), evt.Module, evt.Amount, evt.Reason),
            ct);
    }

    /// <summary>Mails staff that a refund has been waiting for its payout for an unusual time.</summary>
    /// <param name="evt">The overdue refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    public Task HandleAsync(PendingGatewayRefundOverdueEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);

        return SendAsync(
            evt,
            evt.InvoiceId,
            StaffAlertTemplatesSeeder.PendingGatewayRefundOverdueSlug,
            new PendingGatewayRefundOverdueAdminTemplateModel(
                new InvoiceRefTemplateData(evt.InvoiceId), evt.Module, evt.Amount, evt.PendingHours),
            ct);
    }

    /// <summary>Sends one staff alert, keyed by its event.</summary>
    /// <param name="evt">The event the mail reacts to.</param>
    /// <param name="invoiceId">The invoice the refund is for, for the log.</param>
    /// <param name="slug">The template to send.</param>
    /// <param name="data">The template data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task SendAsync(object evt, int invoiceId, string slug, EmailTemplateModel data, CancellationToken ct)
    {
        var to = StaffAlertAddress.Resolve(_settings.Value);
        if (to is null)
        {
            _logger.LogError(
                "Pending refund alert {Slug} for invoice {InvoiceId} not mailed: set {Setting} (or Notifications:ContactEmail).",
                slug, invoiceId, "Notifications:AdminEmail");
            return;
        }

        await StaffAlertTemplatesSeeder.EnsureSeededAsync(_context, ct);
        await _bus.InvokeAsync(
            new SendEmailCommand(to, null, slug, data, IdempotencyKey: EmailIdempotencyKey.ForMessage(evt, slug)),
            ct);
    }
}
