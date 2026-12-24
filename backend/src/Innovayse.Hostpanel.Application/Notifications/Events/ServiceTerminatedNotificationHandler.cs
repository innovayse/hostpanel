using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Extensions;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Services.Events;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Events;

/// <summary>
/// Handles <see cref="ClientServiceTerminatedEvent"/> by mailing the client that their service was terminated.
/// A free trial that ends gets the trial-ended mail instead, so it is skipped here.
/// </summary>
public sealed class ServiceTerminatedNotificationHandler
{
    /// <summary>The module's data context, to seed the template.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the service and the client and sends the mail.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where the client area lives, for the service link.</summary>
    private readonly IOptions<ClientPortalOptions> _clientPortal;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context, to seed the template.</param>
    /// <param name="bus">Resolves the service and the client and sends the mail.</param>
    /// <param name="clientPortal">Where the client area lives, for the service link.</param>
    public ServiceTerminatedNotificationHandler(IHostpanelDbContext context, IMessageBus bus, IOptions<ClientPortalOptions> clientPortal)
    {
        _context = context;
        _bus = bus;
        _clientPortal = clientPortal;
    }

    /// <summary>Mails the client.</summary>
    /// <param name="evt">The termination.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public async Task HandleAsync(ClientServiceTerminatedEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);

        await _bus.SendServiceLifecycleEmailAsync(
            _context,
            _clientPortal.Value,
            evt,
            evt.ServiceId,
            evt.ClientId,
            ServiceLifecycleTemplatesSeeder.TerminatedSlug,
            service => new ServiceTerminatedTemplateModel(service),
            skipEndedTrial: true,
            ct);
    }
}
