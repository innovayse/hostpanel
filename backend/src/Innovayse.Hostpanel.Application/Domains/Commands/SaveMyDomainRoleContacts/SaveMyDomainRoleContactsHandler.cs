using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Domains.Commands.SaveMyDomainRoleContacts;

/// <summary>
/// Saves the administrative, technical and financial contacts of one of the calling client's own domains, refusing every domain
/// that is not theirs.
/// </summary>
/// <remarks>
/// The registrar is not called, so a domain that was never placed at one can have its contacts saved too. The contacts whose
/// holder agreed to it go to the registrar with the next change of the registrant (<see cref="ModifyDomainContact.ModifyDomainContactHandler"/>):
/// a registrar takes the roles only together with the registrant, which the panel does not keep.
/// </remarks>
public sealed class SaveMyDomainRoleContactsHandler
{
    /// <summary>The rule that says a client may only touch their own domains.</summary>
    private readonly IDomainOwnership _ownership;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Parses the phone numbers into the form they are stored in.</summary>
    private readonly IPhoneNumberNormalizer _phones;

    /// <summary>Dates the consent of the contacts.</summary>
    private readonly IClock _clock;

    /// <summary>Records the activity log line, saved with the change it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes a new instance of <see cref="SaveMyDomainRoleContactsHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own domains.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="phones">Parses the phone numbers into the form they are stored in.</param>
    /// <param name="clock">Dates the consent of the contacts.</param>
    /// <param name="activity">Records the activity log line, saved with the change it describes.</param>
    public SaveMyDomainRoleContactsHandler(
        IDomainOwnership ownership, IHostpanelDbContext context, IPhoneNumberNormalizer phones, IClock clock,
        IActivityLogger activity)
    {
        _ownership = ownership;
        _context = context;
        _phones = phones;
        _clock = clock;
        _activity = activity;
    }

    /// <summary>Handles <see cref="SaveMyDomainRoleContactsCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>DOMAIN_NOT_FOUND</c> when the domain is not the caller's.</returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result> HandleAsync(SaveMyDomainRoleContactsCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var ownershipOutcome = await _ownership.RequireOwnedByCallerAsync(cmd.DomainId, ct);
        if (ownershipOutcome.IsFailure)
        {
            return ownershipOutcome;
        }

        var domain = await _context.Domains
            .Include(x => x.RoleContacts)
            .FirstOrDefaultAsync(x => x.Id == cmd.DomainId, ct);
        if (domain is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.DOMAIN_NOT_FOUND);
        }

        var now = _clock.UtcNow;
        foreach (var (role, input) in new[]
        {
            (DomainContactRole.Administrative, cmd.Administrative),
            (DomainContactRole.Technical, cmd.Technical),
            (DomainContactRole.Financial, cmd.Financial),
        })
        {
            domain.SetRoleContact(
                role, input.ToPerson().ToStored(_phones), new DomainRoleContactConsent(input.ShareWithRegistry, input.PublishInWhois, now));
        }

        // Names no person: the log is read by more people than the contacts are.
        await _activity.RecordAsync(
            new ActivityLogEntry(domain.ClientId, $"Saved Domain Contacts - Domain ID: {domain.Id}, Domain: {domain.Name}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
