using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Products.Commands.RemovePluginOffer;

/// <summary>Validates <see cref="RemovePluginOfferCommand"/> before it reaches the handler.</summary>
public sealed class RemovePluginOfferValidator : LocalizedValidator<RemovePluginOfferCommand>
{
    /// <summary>Initializes a new instance of the <see cref="RemovePluginOfferValidator"/> class.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RemovePluginOfferValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ProductId).MustBePositiveId(L["ProductIdInvalid"]);
    }
}
