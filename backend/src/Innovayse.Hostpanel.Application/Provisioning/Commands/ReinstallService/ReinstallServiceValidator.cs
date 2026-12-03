using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;

/// <summary>Validates <see cref="ReinstallServiceCommand"/>.</summary>
public sealed class ReinstallServiceValidator : LocalizedValidator<ReinstallServiceCommand>
{
    /// <summary>Initializes a new instance of the <see cref="ReinstallServiceValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public ReinstallServiceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
