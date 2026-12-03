using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyLicence;

/// <summary>Validates <see cref="GetMyLicenceQuery"/>.</summary>
public sealed class GetMyLicenceValidator : LocalizedValidator<GetMyLicenceQuery>
{
    /// <summary>Initializes a new instance of the <see cref="GetMyLicenceValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public GetMyLicenceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
