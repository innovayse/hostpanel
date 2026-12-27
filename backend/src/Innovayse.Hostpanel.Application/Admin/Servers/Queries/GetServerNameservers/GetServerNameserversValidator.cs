using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerNameservers;

/// <summary>Validates <see cref="GetServerNameserversQuery"/> before it reaches the handler.</summary>
public sealed class GetServerNameserversValidator : LocalizedValidator<GetServerNameserversQuery>
{
    /// <summary>Initializes the validator with the localized messages.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public GetServerNameserversValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServerId).GreaterThan(0).WithMessage(L["ServerIdInvalid"]);
    }
}
