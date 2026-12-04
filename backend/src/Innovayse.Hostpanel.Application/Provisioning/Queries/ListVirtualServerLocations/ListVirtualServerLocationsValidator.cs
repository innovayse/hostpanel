using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerLocations;

/// <summary>Validates <see cref="ListVirtualServerLocationsQuery"/> before the handler executes.</summary>
public sealed class ListVirtualServerLocationsValidator : LocalizedValidator<ListVirtualServerLocationsQuery>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ListVirtualServerLocationsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServerId).MustBePositiveId(L["ServerIdInvalid"]);
    }
}
