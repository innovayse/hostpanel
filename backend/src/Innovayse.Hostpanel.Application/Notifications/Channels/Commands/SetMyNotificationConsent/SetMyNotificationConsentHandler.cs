using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.SetMyNotificationConsent;

/// <summary>
/// Records the caller's answer for one kind of address, with the moment it was given. An opt-out applies at once to every
/// message not yet sent: the dispatcher asks for the consent again before each attempt. An opt-in is for the address the
/// client has at that moment, kept as its fingerprint, and covers no other.
/// </summary>
public sealed class SetMyNotificationConsentHandler
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the caller's client record.</summary>
    private readonly IClientAccess _access;

    /// <summary>Reads the consents for the answer.</summary>
    private readonly MyNotificationConsentReader _reader;

    /// <summary>Reads the fingerprint of the address an opt-in is for.</summary>
    private readonly ClientNotificationAddresses _addresses;

    /// <summary>Records the change on the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of the <see cref="SetMyNotificationConsentHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="access">Resolves the caller's client record.</param>
    /// <param name="reader">Reads the consents for the answer.</param>
    /// <param name="addresses">Reads the fingerprint of the address an opt-in is for.</param>
    /// <param name="activity">Records the change on the client's activity log.</param>
    /// <param name="clock">The clock.</param>
    public SetMyNotificationConsentHandler(
        IHostpanelDbContext context,
        IClientAccess access,
        MyNotificationConsentReader reader,
        ClientNotificationAddresses addresses,
        IActivityLogger activity,
        IClock clock)
    {
        _context = context;
        _access = access;
        _reader = reader;
        _addresses = addresses;
        _activity = activity;
        _clock = clock;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every consent after the change, or the access failure.</returns>
    public async Task<Result<IReadOnlyList<MyNotificationConsentDto>>> HandleAsync(SetMyNotificationConsentCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var clientId = await _access.RequireClientIdAsync(ct);
        if (clientId.IsFailure)
        {
            return Result<IReadOnlyList<MyNotificationConsentDto>>.FailureCode(clientId.ErrorCode!);
        }

        // Read before anything is written: the opt-in covers the address the client has while answering.
        var fingerprint = cmd.Granted ? await _addresses.ReadFingerprintAsync(clientId.Value, cmd.AddressKind, ct) : null;
        if (cmd.Granted && fingerprint is null)
        {
            // An opt-in with no address would show as "on" while covering nothing that could ever be messaged.
            return Result<IReadOnlyList<MyNotificationConsentDto>>.FailureCode(HostpanelErrorCodes.NOTIFICATION_CONSENT_ADDRESS_MISSING);
        }

        if (await ApplyAsync(clientId.Value, cmd, fingerprint, _clock.UtcNow, ct))
        {
            var verb = cmd.Granted ? "Opted in to" : "Opted out of";
            await _activity.RecordAsync(
                new ActivityLogEntry(clientId.Value, $"{verb} notification channel messages by {cmd.AddressKind}"), ct);
            await _context.SaveChangesAsync(ct);
        }

        return Result<IReadOnlyList<MyNotificationConsentDto>>.Success(await _reader.ReadAsync(clientId.Value, ct));
    }

    /// <summary>
    /// Applies the answer to the client's consent row, creating it on the first answer. The first answer is saved on its
    /// own so that a concurrent first answer for the same kind (two tabs, a double click) loses to the unique index
    /// cleanly: the refused row is dropped, the winner's row is read and the answer applied to it, as if this request had
    /// come second. A later change is left staged for the caller's save, together with its activity line.
    /// </summary>
    /// <param name="clientId">The caller's client.</param>
    /// <param name="cmd">The answer.</param>
    /// <param name="fingerprint">The fingerprint of the address an opt-in is for, or <see langword="null"/>.</param>
    /// <param name="now">When it was given (UTC).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the answer changed the consent.</returns>
    /// <exception cref="DbUpdateException">The first answer could not be saved for a reason other than a concurrent one.</exception>
    private async Task<bool> ApplyAsync(
        int clientId, SetMyNotificationConsentCommand cmd, string? fingerprint, DateTimeOffset now, CancellationToken ct)
    {
        var consent = await FindAsync(clientId, cmd, ct);
        if (consent is not null)
        {
            return consent.Set(cmd.Granted, now, fingerprint);
        }

        var created = ClientNotificationConsent.Create(clientId, cmd.AddressKind, cmd.Granted, now, fingerprint);
        _context.ClientNotificationConsents.Add(created);
        try
        {
            await _context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Detached so nothing later in this scope tries to insert it again.
            _context.ClientNotificationConsents.Remove(created);
            var winner = await FindAsync(clientId, cmd, ct);
            if (winner is null)
            {
                throw;
            }

            return winner.Set(cmd.Granted, now, fingerprint);
        }
    }

    /// <summary>Reads the caller's tracked consent row for the command's kind of address.</summary>
    /// <param name="clientId">The caller's client.</param>
    /// <param name="cmd">The answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The row, or <see langword="null"/> when the client never answered for the kind.</returns>
    private Task<ClientNotificationConsent?> FindAsync(int clientId, SetMyNotificationConsentCommand cmd, CancellationToken ct) =>
        _context.ClientNotificationConsents.FirstOrDefaultAsync(c => c.ClientId == clientId && c.AddressKind == cmd.AddressKind, ct);
}
