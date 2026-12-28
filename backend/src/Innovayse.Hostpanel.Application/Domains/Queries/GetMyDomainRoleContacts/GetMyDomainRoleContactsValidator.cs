using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Domains.Queries.GetMyDomainRoleContacts;

/// <summary>Validates <see cref="GetMyDomainRoleContactsQuery"/> inputs before the handler executes.</summary>
public sealed class GetMyDomainRoleContactsValidator : LocalizedValidator<GetMyDomainRoleContactsQuery>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public GetMyDomainRoleContactsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.DomainId).MustBePositiveId(L["DomainIdRequired"]);
    }
}
