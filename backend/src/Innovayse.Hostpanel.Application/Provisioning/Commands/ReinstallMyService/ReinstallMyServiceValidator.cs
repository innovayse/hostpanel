using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallMyService;

/// <summary>Validates <see cref="ReinstallMyServiceCommand"/>.</summary>
public sealed class ReinstallMyServiceValidator : LocalizedValidator<ReinstallMyServiceCommand>
{
    /// <summary>Initializes a new instance of the <see cref="ReinstallMyServiceValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public ReinstallMyServiceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
