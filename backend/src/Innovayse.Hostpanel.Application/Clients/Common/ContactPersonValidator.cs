using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Clients;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>
/// The one rule for a person a client types in: every field is required and fits its column, the email address is one and the
/// phone number carries its country code. Shared by the domain contacts and the payer of an order.
/// </summary>
public sealed class ContactPersonValidator : LocalizedValidator<ContactPersonDto>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public ContactPersonValidator(IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage(L["ContactPersonFirstNameRequired"])
            .MaximumLength(ContactPerson.NameMaxLength).WithMessage(L["ContactPersonFirstNameTooLong", ContactPerson.NameMaxLength]);
        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage(L["ContactPersonLastNameRequired"])
            .MaximumLength(ContactPerson.NameMaxLength).WithMessage(L["ContactPersonLastNameTooLong", ContactPerson.NameMaxLength]);

        // No address comes with the person, so only an international number (with its country calling code) parses.
        RuleFor(x => x.Phone)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(L["ContactPersonPhoneRequired"])
            .MaximumLength(ContactPerson.PhoneMaxLength).WithMessage(L["ContactPersonPhoneInvalid"])
            .MustBePhoneNumber(phones, _ => null, L["ContactPersonPhoneInvalid"]);
        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(L["ContactPersonEmailRequired"])
            .EmailAddress().WithMessage(L["ContactPersonEmailInvalid"])
            .MaximumLength(ContactPerson.EmailMaxLength).WithMessage(L["ContactPersonEmailInvalid"]);
    }
}
