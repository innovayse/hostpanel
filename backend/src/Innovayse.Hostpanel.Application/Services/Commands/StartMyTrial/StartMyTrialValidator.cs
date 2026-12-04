using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Products;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Services.Commands.StartMyTrial;

/// <summary>Validates <see cref="StartMyTrialCommand"/> before the handler executes.</summary>
public sealed class StartMyTrialValidator : LocalizedValidator<StartMyTrialCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public StartMyTrialValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ProductId).MustBePositiveId(L["StartTrialProductIdInvalid"]);

        // Shape only: whether the location is one the product allows and the platform offers is the handler's call.
        RuleFor(x => x.LocationId)
            .Must(id => id is null || (id.Length <= Product.LocationIdMaxLength && !string.IsNullOrWhiteSpace(id)))
            .WithMessage(L["PlaceOrderItemLocationInvalid"]);

        // Shape only: whether it is a public key, and whether the product's platform needs one, is the order handler's call.
        RuleFor(x => x.SshPublicKey)
            .MaximumLength(SshLimits.MaxPublicKeyLength).WithMessage(L["SshPublicKeyTooLong"]);
    }
}
