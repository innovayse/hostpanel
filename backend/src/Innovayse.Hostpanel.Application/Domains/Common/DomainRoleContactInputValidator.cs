using FluentValidation;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>Validates the person of a <see cref="DomainRoleContactInput"/> with the rule every typed person has.</summary>
public sealed class DomainRoleContactInputValidator : LocalizedValidator<DomainRoleContactInput>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public DomainRoleContactInputValidator(IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        // An empty name keeps the field names of the person, so a refusal still reads "technical.lastName".
        RuleFor(x => x.ToPerson()).SetValidator(new ContactPersonValidator(localizer, phones)).OverridePropertyName(string.Empty);
    }
}
