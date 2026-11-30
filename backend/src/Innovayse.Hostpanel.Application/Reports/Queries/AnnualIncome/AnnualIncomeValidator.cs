using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Reports.Queries.AnnualIncome;

/// <summary>
/// Validator for <see cref="AnnualIncomeQuery"/>. Its inputs are an optional year, which every
/// value of (including <see langword="null"/>) is valid, and an optional currency code, which must be the shape of one
/// (a well-formed code no invoice carries answers with zeros).
/// </summary>
public sealed class AnnualIncomeValidator : LocalizedValidator<AnnualIncomeQuery>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public AnnualIncomeValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.Currency).MustBeCurrencyCode(L["CurrencyCodeInvalid"]).When(x => x.Currency is not null);
    }
}
