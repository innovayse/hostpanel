using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerReconciliation;

/// <summary>Validates <see cref="ListVirtualServerReconciliationQuery"/> before the handler executes.</summary>
public sealed class ListVirtualServerReconciliationValidator : LocalizedValidator<ListVirtualServerReconciliationQuery>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ListVirtualServerReconciliationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServerId).MustBePositiveId(L["ServerIdInvalid"]);
    }
}
