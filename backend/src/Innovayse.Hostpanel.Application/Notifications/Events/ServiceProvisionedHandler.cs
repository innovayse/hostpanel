using Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerNameservers;
using Innovayse.Hostpanel.Application.Clients.Common.Enums;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Notifications.Commands.SendEmail;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetPanelLoginDetails;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Application.Services.Queries.GetService;
using Innovayse.Hostpanel.Domain.Provisioning.Events;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Events;

/// <summary>Handles <see cref="ServiceProvisionedEvent"/> and dispatches a service-ready notification email.</summary>
public sealed class ServiceProvisionedHandler
{
    /// <summary>The Wolverine bus this handler dispatches the notification email through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where the client area lives, for the service page link.</summary>
    private readonly IOptions<ClientPortalOptions> _clientPortal;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">The Wolverine bus this handler dispatches the notification email through.</param>
    /// <param name="clientPortal">Where the client area lives, for the service page link.</param>
    public ServiceProvisionedHandler(IMessageBus bus, IOptions<ClientPortalOptions> clientPortal)
    {
        _bus = bus;
        _clientPortal = clientPortal;
    }

    /// <summary>Resolves the client email and sends a service-provisioned notification email.</summary>
    /// <param name="evt">The service provisioned domain event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public async Task HandleAsync(ServiceProvisionedEvent evt, CancellationToken ct)
    {
        var service = (await _bus.InvokeAsync<Result<ServiceDetailDto>>(new GetServiceQuery(evt.ServiceId), ct)).Value;
        if (service is null)
        {
            return;
        }

        var client = await _bus.FindClientBriefAsync(evt.ClientId, withEmail: true, ct);
        if (client is not { Email: { } email })
        {
            return;
        }

        var data = new ServiceProvisionedTemplateModel(new ProvisionedServiceTemplateData(
            evt.ServiceId,
            evt.ProvisioningRef,
            service.ProductName,
            _clientPortal.Value.ServiceUrl(evt.ServiceId),
            NullIfBlank(service.Domain),
            NullIfBlank(service.Account.Username),
            await FindPanelUrlAsync(service, ct),
            NullIfBlank(service.Account.DedicatedIp) ?? NullIfBlank(service.Server?.IpAddress),
            await FindNameserversAsync(service, ct)));

        await _bus.InvokeAsync(
            new SendEmailCommand(
                email,
                client.Language,
                "service-provisioned",
                data,
                new ContactCopy(evt.ClientId, ContactNotification.Product),
                IdempotencyKey: EmailIdempotencyKey.ForMessage(evt, "service-provisioned")),
            ct);
    }

    /// <summary>Turns a blank value into none, so a template's condition leaves its line out.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The value, or null when it holds nothing.</returns>
    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>Asks the server's panel where a person signs in to it.</summary>
    /// <param name="service">The provisioned service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address, or null when the service has no server or its panel names none: the mail is sent without it.</returns>
    private async Task<string?> FindPanelUrlAsync(ServiceDetailDto service, CancellationToken ct)
    {
        if (service.ServerId is null)
        {
            return null;
        }

        // The panel's login details without the password.
        var login = await _bus.InvokeAsync<Result<PanelLoginDetailsDto>>(new GetPanelLoginDetailsQuery(service.Id), ct);
        return login.IsSuccess ? NullIfBlank(login.Value!.LoginUrl) : null;
    }

    /// <summary>Reads the nameservers of the service's server.</summary>
    /// <param name="service">The provisioned service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The names separated by commas, or null when there is none.</returns>
    private async Task<string?> FindNameserversAsync(ServiceDetailDto service, CancellationToken ct)
    {
        if (service.ServerId is not { } serverId)
        {
            return null;
        }

        var names = await _bus.InvokeAsync<Result<IReadOnlyList<string>>>(new GetServerNameserversQuery(serverId), ct);
        return names.Value is { Count: > 0 } set ? string.Join(", ", set) : null;
    }
}
