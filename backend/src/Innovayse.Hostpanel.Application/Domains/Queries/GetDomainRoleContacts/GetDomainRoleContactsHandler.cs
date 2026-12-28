using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Domains.Queries.GetDomainRoleContacts;

/// <summary>Reads the administrative, technical and financial contacts the panel holds for a domain.</summary>
public sealed class GetDomainRoleContactsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of <see cref="GetDomainRoleContactsHandler"/>.</summary>
    /// <param name="context">The module's data context.</param>
    public GetDomainRoleContactsHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles <see cref="GetDomainRoleContactsQuery"/>.</summary>
    /// <param name="query">The domain to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contacts, each null until it is saved, or <c>DOMAIN_NOT_FOUND</c> when the id names no domain.</returns>
    public async Task<Result<DomainRoleContactsDto>> HandleAsync(GetDomainRoleContactsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var domain = await _context.Domains
            .AsNoTracking()
            .Include(x => x.RoleContacts)
            .FirstOrDefaultAsync(x => x.Id == query.DomainId, ct);
        if (domain is null)
        {
            return Result<DomainRoleContactsDto>.FailureCode(HostpanelErrorCodes.DOMAIN_NOT_FOUND);
        }

        return Result.Success(new DomainRoleContactsDto(
            PersonIn(domain, DomainContactRole.Administrative),
            PersonIn(domain, DomainContactRole.Technical),
            PersonIn(domain, DomainContactRole.Financial)));
    }

    /// <summary>Finds who holds a role for the domain.</summary>
    /// <param name="domain">The domain, with its role contacts loaded.</param>
    /// <param name="role">The role to look up.</param>
    /// <returns>The person, or <see langword="null"/> when nobody was saved for the role yet.</returns>
    private static DomainRoleContactDto? PersonIn(RegisteredDomain domain, DomainContactRole role)
    {
        return domain.RoleContacts.FirstOrDefault(contact => contact.Role == role) is { } held
            ? new DomainRoleContactDto(
                held.FirstName, held.LastName, held.Phone, held.Email, held.ShareConsentAt != null, held.ShareConsentAt, held.PublishInWhois)
            : null;
    }
}
