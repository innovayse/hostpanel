using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Clients.Commands.UpdateContact;

/// <summary>Loads the client aggregate and updates the specified contact.</summary>
public sealed class UpdateContactHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Records the activity log line for this action, saved with the change it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Parses the phone number into the form it is stored in.</summary>
    private readonly IPhoneNumberNormalizer _phones;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Records the activity log line for this action, saved with the change it describes.</param>
    /// <param name="phones">Parses the phone number into the form it is stored in.</param>
    public UpdateContactHandler(IHostpanelDbContext context, IActivityLogger activity, IPhoneNumberNormalizer phones)
    {
        _context = context;
        _activity = activity;
        _phones = phones;
    }

    /// <summary>Updates a contact on the specified client and saves.</summary>
    /// <param name="cmd">The update contact command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>CLIENT_NOT_FOUND</c> when the id names no client. The aggregate refuses with
    /// <c>CLIENT_CONTACT_NOT_FOUND</c> when the client has no contact with that id, whether it is
    /// another account's or does not exist at all, one answer for both, with
    /// <c>CONTACT_EMAIL_IN_USE</c> when another contact of the client has the address, and with
    /// <c>CLIENT_RECORD_CLOSED</c> when the account is closed; <c>PHONE_NUMBER_INVALID</c> when the phone number is
    /// changed to one that is not valid.
    /// </returns>
    public async Task<Result> HandleAsync(UpdateContactCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var client = await _context.Clients
            .Include(c => c.Contacts)
            .FirstOrDefaultAsync(c => c.Id == cmd.ClientId, ct);
        if (client is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CLIENT_NOT_FOUND);
        }

        // The number is judged against the contact's stored one: an unchanged legacy value stays saveable, a changed one
        // must be valid. A contact the client does not have is left to the aggregate, which refuses it.
        var stored = client.Contacts.FirstOrDefault(c => c.Id == cmd.ContactId)?.Phone;
        if (!_phones.TryToStoredPhone(cmd.Phone, cmd.Address.Country, stored, out var phone))
        {
            return Result.FailureCode(HostpanelErrorCodes.PHONE_NUMBER_INVALID);
        }

        client.UpdateContact(cmd.ContactId, cmd.ToDetails(phone));

        await _activity.RecordAsync(
            new ActivityLogEntry(client.Id, $"Modified Contact - Client ID: {client.Id} - Contact ID: {cmd.ContactId}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
