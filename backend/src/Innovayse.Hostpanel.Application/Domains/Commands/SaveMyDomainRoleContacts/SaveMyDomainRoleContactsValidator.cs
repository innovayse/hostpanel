using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Domains.Commands.SaveMyDomainRoleContacts;

/// <summary>Validates <see cref="SaveMyDomainRoleContactsCommand"/> before it reaches the handler.</summary>
public sealed class SaveMyDomainRoleContactsValidator : LocalizedValidator<SaveMyDomainRoleContactsCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public SaveMyDomainRoleContactsValidator(IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        var contact = new DomainRoleContactInputValidator(localizer, phones);

        RuleFor(x => x.DomainId).MustBePositiveId(L["DomainIdRequired"]);
        RuleFor(x => x.Administrative).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
        RuleFor(x => x.Technical).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
        RuleFor(x => x.Financial).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
    }
}
