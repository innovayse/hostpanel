using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocationNames;

/// <summary>Validates <see cref="ListProductLocationNamesQuery"/> before the handler executes.</summary>
public sealed class ListProductLocationNamesValidator : LocalizedValidator<ListProductLocationNamesQuery>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ListProductLocationNamesValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ProductId).MustBePositiveId(L["ProductIdInvalid"]);
    }
}
