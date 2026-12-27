using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Orders.Queries.GetOrderReferenceByLine;

/// <summary>Validates <see cref="GetOrderReferenceByLineQuery"/> before it reaches the handler.</summary>
public sealed class GetOrderReferenceByLineValidator : LocalizedValidator<GetOrderReferenceByLineQuery>
{
    /// <summary>Initializes the validator with the localized messages.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public GetOrderReferenceByLineValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.OrderItemId).MustBePositiveId(L["OrderItemIdInvalid"]);
    }
}
