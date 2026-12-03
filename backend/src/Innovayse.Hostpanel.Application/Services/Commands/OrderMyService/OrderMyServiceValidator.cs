using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Services;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Services.Commands.OrderMyService;

/// <summary>Validates <see cref="OrderMyServiceCommand"/> before the handler executes.</summary>
public sealed class OrderMyServiceValidator : LocalizedValidator<OrderMyServiceCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public OrderMyServiceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ProductId).MustBePositiveId(L["OrderServiceProductIdInvalid"]);
        RuleFor(x => x.BillingCycle).IsInEnum().WithMessage(L["OrderServiceBillingCycleInvalid"]);

        // Shape only: whether the product allows the location and the platform offers it is the handler's call.
        RuleFor(x => x.LocationId)
            .Must(id => id is null || (id.Length <= Product.LocationIdMaxLength && !string.IsNullOrWhiteSpace(id)))
            .WithMessage(L["PlaceOrderItemLocationInvalid"]);

        // Shape only: whether it is a public key, and whether the product's platform needs one, is the order handler's call.
        RuleFor(x => x.SshPublicKey)
            .MaximumLength(SshLimits.MaxPublicKeyLength).WithMessage(L["SshPublicKeyTooLong"]);

        // Shape only: whether the product is a licence and the address one a licence can have is the order handler's call.
        RuleFor(x => x.LicenceBinding)
            .MaximumLength(ClientService.LicenceBindingMaxLength).WithMessage(L["LicenceBindingInvalid"]);
    }
}
