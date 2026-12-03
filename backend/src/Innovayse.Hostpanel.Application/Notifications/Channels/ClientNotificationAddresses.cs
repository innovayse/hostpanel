using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// Reads a client's current address of one kind, fresh, and its keyed fingerprint: the one place both the consent (when
/// the client agrees) and the dispatcher (before each message) take the address from, so the two always compare the same
/// thing. The address is never stored and never logged.
/// </summary>
public sealed class ClientNotificationAddresses
{
    /// <summary>The data context the phone is read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the sign-in address is asked through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Fingerprints the address.</summary>
    private readonly INotificationAddressFingerprints _fingerprints;

    /// <summary>Initializes a new instance of the <see cref="ClientNotificationAddresses"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="bus">The bus the sign-in address is asked through.</param>
    /// <param name="fingerprints">Fingerprints the address.</param>
    public ClientNotificationAddresses(IHostpanelDbContext context, IMessageBus bus, INotificationAddressFingerprints fingerprints)
    {
        _context = context;
        _bus = bus;
        _fingerprints = fingerprints;
    }

    /// <summary>Reads the client's current address of one kind.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="kind">The kind of address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address, or <see langword="null"/> when the client has none of the kind.</returns>
    public async Task<string?> ReadAsync(int clientId, NotificationAddressKind kind, CancellationToken ct)
    {
        var address = kind switch
        {
            NotificationAddressKind.Phone => await _context.Clients.AsNoTracking()
                .Where(c => c.Id == clientId)
                .Select(c => c.Phone)
                .FirstOrDefaultAsync(ct),
            NotificationAddressKind.Email => (await _bus.FindClientBriefAsync(clientId, withEmail: true, ct))?.Email,
            _ => null,
        };

        return string.IsNullOrWhiteSpace(address) ? null : address;
    }

    /// <summary>The fingerprint of an address.</summary>
    /// <param name="kind">The kind of address.</param>
    /// <param name="address">The address, or <see langword="null"/> when there is none.</param>
    /// <returns>The fingerprint, or <see langword="null"/> for no address.</returns>
    public string? Fingerprint(NotificationAddressKind kind, string? address) =>
        string.IsNullOrWhiteSpace(address) ? null : _fingerprints.Compute(kind, address);

    /// <summary>The fingerprint of the client's current address of one kind.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="kind">The kind of address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fingerprint, or <see langword="null"/> when the client has no address of the kind.</returns>
    public async Task<string?> ReadFingerprintAsync(int clientId, NotificationAddressKind kind, CancellationToken ct) =>
        Fingerprint(kind, await ReadAsync(clientId, kind, ct));
}
