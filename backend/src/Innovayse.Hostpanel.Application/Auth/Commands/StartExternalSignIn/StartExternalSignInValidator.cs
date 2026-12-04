using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Auth;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Auth.Commands.StartExternalSignIn;

/// <summary>Validator for <see cref="StartExternalSignInCommand"/>: a provider key and, when given, a local return path.</summary>
public sealed class StartExternalSignInValidator : LocalizedValidator<StartExternalSignInCommand>
{
    /// <summary>Initializes the validator.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public StartExternalSignInValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ProviderKey)
            .NotEmpty()
            .MaximumLength(ExternalLogin.MaxProviderKeyLength)
            .WithMessage(L["ExternalSignInProviderRequired"]);

        RuleFor(x => x.ReturnPath)
            .Must(path => path is null || ExternalSignInAttempt.IsLocalReturnPath(path))
            .WithMessage(L["ExternalSignInReturnPathInvalid"]);
    }
}
