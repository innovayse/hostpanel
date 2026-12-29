using FluentValidation;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Orders.Commands.PlaceOrder;

/// <summary>Validates <see cref="PlaceOrderCommand"/> before it reaches the handler.</summary>
/// <remarks>
/// Registered Scoped, like every other validator (<c>Program.cs</c>'s
/// <c>AddValidatorsFromAssemblyContaining</c> call): load-bearing here specifically, because this
/// validator injects the Scoped <see cref="ICurrentUserService"/> to decide whether the guest
/// registration fields are required. A Singleton registration would make this validator a captive
/// dependency serving every checkout the first caller's identity.
/// </remarks>
public sealed class PlaceOrderValidator : LocalizedValidator<PlaceOrderCommand>
{
    /// <summary>Shortest registration period a domain line may ask for, in years.</summary>
    private const int MinYears = 1;

    /// <summary>Longest registration period a domain line may ask for, in years.</summary>
    private const int MaxYears = 10;

    /// <summary>Shortest authorization code a transfer is accepted with, the same as the transfer command's.</summary>
    private const int MinEppCodeLength = 6;

    /// <summary>Initialises all validation rules for placing an order.</summary>
    /// <param name="caller">
    /// Who is checking out. The command names no client, so whether the registration
    /// fields are required is a question about the credential rather than about the message.
    /// </param>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public PlaceOrderValidator(ICurrentUserService caller, IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        RuleFor(x => x.PaymentMethod).NotEmpty().WithMessage(L["PlaceOrderPaymentMethodRequired"]);
        RuleFor(x => x.Items).NotEmpty().WithMessage(L["PlaceOrderItemsRequired"]);

        // The same limit as the client record's phone column the number is stored in.
        RuleFor(x => x.PhoneNumber)
            .MaximumLength(50).WithMessage(L["ClientPhoneInvalid"])
            .When(x => x.PhoneNumber is not null);
        // A guest order carries no address, so only an international number (with its country calling code) parses.
        RuleFor(x => x.PhoneNumber).MustBePhoneNumber(phones, _ => null, L["PhoneNumberInvalid"]);

        RuleFor(x => x.Payer!).SetValidator(new ContactPersonValidator(localizer, phones)).When(x => x.Payer is not null);
        RuleFor(x => x.DomainContacts!).SetValidator(new DomainRoleContactsInputValidator(localizer, phones)).When(x => x.DomainContacts is not null);

        // Shape only. Whether the code names a currency this panel offers is an I/O question,
        // and no validator here reads the database; the handler asks it and refuses with the
        // matching error code.
        RuleFor(x => x.Currency)
            .MustBeCurrencyCode(L["CurrencyCodeInvalid"])
            .When(x => x.Currency is not null);

        // Shape only. Whether the bundle exists, is active and matches the lines is a question for the
        // database, which the handler asks and refuses with the matching error code.
        RuleFor(x => x.BundleId)
            .GreaterThan(0).WithMessage(L["PlaceOrderBundleIdInvalid"])
            .When(x => x.BundleId is not null);

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).GreaterThan(0).WithMessage(L["PlaceOrderItemProductIdInvalid"]);
            item.RuleFor(i => i.BillingCycle).IsInEnum().WithMessage(L["PlaceOrderItemBillingCycleInvalid"]);

            // The registry's extra values belong to a registration or a transfer; the fields they must match are the
            // registrar plugin's and need the domain's extension, so the handler checks them.
            item.RuleFor(i => i.ExtendedAttributes)
                .Must(attributes => attributes is null or { Count: 0 })
                .When(i => i.DomainAction is not (DomainAction.Register or DomainAction.Transfer))
                .WithMessage(L["PlaceOrderItemExtendedAttributesNotAllowed"]);

            // Shape only: whether each answer fits its group is the domain's call once the groups are read
            // (ProductOptionSelection), which the handler makes and refuses with PRODUCT_OPTION_ANSWER_INVALID.
            item.RuleFor(i => i.Options)
                .Must(OptionsWellFormed)
                .When(i => i.Options is { Count: > 0 })
                .WithMessage(L["PlaceOrderItemOptionsInvalid"]);
            item.RuleFor(i => i.Options)
                .Must(options => options is null or { Count: 0 })
                .When(i => i.DomainAction is not null)
                .WithMessage(L["PlaceOrderItemOptionsInvalid"]);

            // Shape only: whether the location is one the product allows and the platform offers is the handler's call
            // (PRODUCT_LOCATION_INVALID); a domain line has no server to place.
            item.RuleFor(i => i.LocationId)
                .Must(id => id is null || id.Length <= Product.LocationIdMaxLength)
                .WithMessage(L["PlaceOrderItemLocationInvalid"]);
            item.RuleFor(i => i.LocationId)
                .Empty()
                .When(i => i.DomainAction is not null)
                .WithMessage(L["PlaceOrderItemLocationInvalid"]);

            // Shape only: whether it is a public key, and whether the product's platform needs one, is the handler's call
            // (PRODUCT_SSH_KEY_REQUIRED, PRODUCT_SSH_KEY_INVALID); a domain line has no server to put a key on.
            item.RuleFor(i => i.SshPublicKey)
                .MaximumLength(SshLimits.MaxPublicKeyLength).WithMessage(L["SshPublicKeyTooLong"]);
            item.RuleFor(i => i.SshPublicKey)
                .Empty()
                .When(i => i.DomainAction is not null)
                .WithMessage(L["PlaceOrderItemSshKeyInvalid"]);

            // Domain lines are checked here so the handler never prices or saves a line with an
            // unknown action, no name to price, or a transfer that could never be carried out.
            item.When(i => i.DomainAction is not null, () =>
            {
                item.RuleFor(i => i.DomainAction!.Value).IsInEnum().WithMessage(L["PlaceOrderItemDomainActionInvalid"]);
                // The one domain name rule, so a name registration would refuse is refused here, before the payer pays
                // for a line the fulfilment could never register.
                item.RuleFor(i => i.Domain)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty().WithMessage(L["DomainNameRequired"])
                    .Must(DomainNameRules.IsValidName).WithMessage(L["DomainNameInvalid"]);
                item.RuleFor(i => i.Years)
                    .InclusiveBetween(MinYears, MaxYears)
                    .When(i => i.Years is not null)
                    .WithMessage(L["DomainYearsRange"]);
                item.RuleFor(i => i.EppCode)
                    .NotEmpty()
                    .MinimumLength(MinEppCodeLength)
                    .When(i => i.DomainAction == DomainAction.Transfer)
                    .WithMessage(L["DomainEppCodeRequired"]);
            });
        });

        // Guest checkout is "no credential", not "no client id in the body". The handler
        // makes the same call, and it has to be the same call: a caller who could decide
        // which branch applied could place an order against an account that is not theirs.
        When(_ => caller.UserId is null, () =>
        {
            RuleFor(x => x.FirstName).NotEmpty().WithMessage(L["PlaceOrderGuestFirstNameRequired"]);
            RuleFor(x => x.LastName).NotEmpty().WithMessage(L["PlaceOrderGuestLastNameRequired"]);
            RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage(L["PlaceOrderGuestEmailRequired"]);
            RuleFor(x => x.Password).NotEmpty().WithMessage(L["PlaceOrderGuestPasswordRequired"]);
        });
    }

    /// <summary>
    /// Checks the shape of a line's option answers: few enough, each group once, positive ids, no negative amount and no
    /// text longer than an option can hold.
    /// </summary>
    /// <param name="options">The line's answers.</param>
    /// <returns><see langword="true"/> when the answers are well formed.</returns>
    private static bool OptionsWellFormed(IReadOnlyList<PlaceOrderOptionDto>? options)
    {
        if (options is null)
        {
            return true;
        }

        return options.Count <= ProductOptionSelection.MaxAnswers
            && options.All(o => o is not null
                && o.GroupId > 0
                && (o.OptionId is null or > 0)
                && (o.Quantity is null or >= 0)
                && (o.Text?.Length ?? 0) <= ChosenProductOption.TextMaxLength)
            && options.Select(o => o.GroupId).Distinct().Count() == options.Count;
    }
}
