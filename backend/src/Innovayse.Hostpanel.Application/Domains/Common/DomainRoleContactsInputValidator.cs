using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>Validates a <see cref="DomainRoleContactsInput"/>: every role is held by a valid person.</summary>
public sealed class DomainRoleContactsInputValidator : LocalizedValidator<DomainRoleContactsInput>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public DomainRoleContactsInputValidator(IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        var contact = new DomainRoleContactInputValidator(localizer, phones);

        RuleFor(x => x.Administrative).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
        RuleFor(x => x.Technical).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
        RuleFor(x => x.Financial).NotNull().WithMessage(L["DomainRoleContactsRequired"]).SetValidator(contact);
    }
}
