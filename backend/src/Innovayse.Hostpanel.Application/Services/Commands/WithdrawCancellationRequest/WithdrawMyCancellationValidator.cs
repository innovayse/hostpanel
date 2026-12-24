using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;

/// <summary>Validates <see cref="WithdrawMyCancellationCommand"/> before the handler executes.</summary>
public sealed class WithdrawMyCancellationValidator : LocalizedValidator<WithdrawMyCancellationCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public WithdrawMyCancellationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
