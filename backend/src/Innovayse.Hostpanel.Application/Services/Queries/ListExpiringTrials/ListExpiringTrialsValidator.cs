using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Services.Queries.ListExpiringTrials;

/// <summary>Validates <see cref="ListExpiringTrialsQuery"/>.</summary>
public sealed class ListExpiringTrialsValidator : LocalizedValidator<ListExpiringTrialsQuery>
{
    /// <summary>Initializes the rules.</summary>
    /// <param name="localizer">Validator sentences.</param>
    public ListExpiringTrialsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.Page).MustBePage(L["ServicePageInvalid"]);
        RuleFor(x => x.PageSize).MustBePageSize(PagingLimits.MaxPageSize, L["ServicePageSizeInvalid"]);
    }
}
