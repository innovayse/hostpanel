using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerPlans;

/// <summary>Validates <see cref="ListVirtualServerPlansQuery"/> before the handler executes.</summary>
public sealed class ListVirtualServerPlansValidator : LocalizedValidator<ListVirtualServerPlansQuery>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ListVirtualServerPlansValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServerId).MustBePositiveId(L["ServerIdInvalid"]);
    }
}
