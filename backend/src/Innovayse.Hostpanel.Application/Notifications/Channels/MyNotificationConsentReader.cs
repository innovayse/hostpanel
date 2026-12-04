using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>Reads one client's notification consents, for the portal's preferences and the answer after a change.</summary>
public sealed class MyNotificationConsentReader
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the sign-in address is asked through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes a new instance of the <see cref="MyNotificationConsentReader"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="bus">The bus the sign-in address is asked through.</param>
    public MyNotificationConsentReader(IHostpanelDbContext context, IMessageBus bus)
    {
        _context = context;
        _bus = bus;
    }

    /// <summary>Reads every address kind with the client's answer.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per address kind, phone first.</returns>
    public async Task<IReadOnlyList<MyNotificationConsentDto>> ReadAsync(int clientId, CancellationToken ct)
    {
        var offered = await _context.NotificationChannelSubscriptions
            .AsNoTracking()
            .Where(s => s.ClientAddressKind != null && s.ClientEventKinds.Count > 0)
            .Select(s => s.ClientAddressKind!.Value)
            .Distinct()
            .ToListAsync(ct);
        var consents = await _context.ClientNotificationConsents
            .AsNoTracking()
            .Where(c => c.ClientId == clientId)
            .ToListAsync(ct);
        var phone = await _context.Clients.AsNoTracking()
            .Where(c => c.Id == clientId)
            .Select(c => c.Phone)
            .FirstOrDefaultAsync(ct);
        var email = (await _bus.FindClientBriefAsync(clientId, withEmail: true, ct))?.Email;

        return Enum.GetValues<NotificationAddressKind>()
            .Select(kind =>
            {
                var consent = consents.FirstOrDefault(c => c.AddressKind == kind);
                var hasAddress = kind == NotificationAddressKind.Phone
                    ? phone is not null && NotificationRecipient.IsE164(phone)
                    : email is not null && NotificationRecipient.IsEmail(email);
                return new MyNotificationConsentDto(
                    kind,
                    offered.Contains(kind),
                    hasAddress,
                    consent?.IsGranted ?? false,
                    consent?.GrantedAt,
                    consent?.RevokedAt,
                    consent?.AddressChangedAt);
            })
            .ToList();
    }
}
