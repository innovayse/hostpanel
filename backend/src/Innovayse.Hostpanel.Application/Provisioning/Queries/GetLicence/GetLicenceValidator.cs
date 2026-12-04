using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetLicence;

/// <summary>Validates <see cref="GetLicenceQuery"/>.</summary>
public sealed class GetLicenceValidator : LocalizedValidator<GetLicenceQuery>
{
    /// <summary>Initializes a new instance of the <see cref="GetLicenceValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public GetLicenceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
