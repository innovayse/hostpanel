using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListLicenceProducts;

/// <summary>Validates <see cref="ListLicenceProductsQuery"/>.</summary>
public sealed class ListLicenceProductsValidator : LocalizedValidator<ListLicenceProductsQuery>
{
    /// <summary>Initializes a new instance of the <see cref="ListLicenceProductsValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public ListLicenceProductsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServerId).MustBePositiveId(L["ServerIdInvalid"]);
    }
}
