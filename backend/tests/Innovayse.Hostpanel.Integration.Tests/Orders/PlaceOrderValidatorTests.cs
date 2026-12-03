using FluentValidation.TestHelper;
using Innovayse.Hostpanel.Application.Orders.Commands.PlaceOrder;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Phones;
using Innovayse.Hostpanel.Integration.Tests.Shared;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary>
/// The shape rule <see cref="PlaceOrderValidator"/> applies to the bundle a checkout names, without a database:
/// whether the bundle exists and matches the lines is the handler's question, only the id's shape is asked here.
/// </summary>
public sealed class PlaceOrderValidatorTests
{
    /// <summary>Validator instance under test, for a signed-in caller so no guest field is required.</summary>
    private readonly PlaceOrderValidator _validator = new(new FixedUser("subject"), new EchoLocalizer<ApplicationValidationMessages>(), new PhoneNumberNormalizer());

    /// <summary>Builds a valid signed-in order with the bundle under test.</summary>
    /// <param name="bundleId">The bundle to put on the command.</param>
    /// <returns>The command.</returns>
    private static PlaceOrderCommand Command(int? bundleId) => new(
        null, null, null, null, null, "bank_transfer",
        [new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null)],
        BundleId: bundleId);

    /// <summary>An order of single products and an order naming a bundle both pass.</summary>
    /// <param name="bundleId">No bundle, or the id of one.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(42)]
    public void BundleId_WhenAbsentOrPositive_Passes(int? bundleId)
    {
        _validator.TestValidate(Command(bundleId)).ShouldNotHaveValidationErrorFor(x => x.BundleId);
    }

    /// <summary>A bundle id that is not positive is refused with the bundle sentence.</summary>
    /// <param name="bundleId">Zero or a negative id.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BundleId_WhenNotPositive_IsRefused(int bundleId)
    {
        _validator.TestValidate(Command(bundleId))
            .ShouldHaveValidationErrorFor(x => x.BundleId)
            .WithErrorMessage("text:PlaceOrderBundleIdInvalid");
    }

    /// <summary>Well formed option answers on a product line pass.</summary>
    [Fact]
    public void Options_WhenWellFormed_Pass()
    {
        var command = WithItem(new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null,
            Options: [new PlaceOrderOptionDto(1, OptionId: 11), new PlaceOrderOptionDto(2, Quantity: 0), new PlaceOrderOptionDto(3, Text: "srv1")]));

        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>A malformed answer is refused with the options sentence.</summary>
    /// <param name="groupId">The group answered.</param>
    /// <param name="optionId">The option named.</param>
    /// <param name="quantity">The amount sent.</param>
    [Theory]
    [InlineData(0, null, null)]
    [InlineData(1, 0, null)]
    [InlineData(1, null, -1)]
    public void Options_WhenMalformed_AreRefused(int groupId, int? optionId, int? quantity)
    {
        var command = WithItem(new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null,
            Options: [new PlaceOrderOptionDto(groupId, optionId, quantity)]));

        _validator.TestValidate(command).ShouldHaveAnyValidationError().WithErrorMessage("text:PlaceOrderItemOptionsInvalid");
    }

    /// <summary>A group answered twice, or a text longer than an option holds, is refused.</summary>
    [Fact]
    public void Options_WhenDuplicatedOrTooLong_AreRefused()
    {
        var duplicated = WithItem(new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null,
            Options: [new PlaceOrderOptionDto(1, OptionId: 11), new PlaceOrderOptionDto(1, OptionId: 12)]));
        var tooLong = WithItem(new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null,
            Options: [new PlaceOrderOptionDto(3, Text: new string('a', 256))]));

        _validator.TestValidate(duplicated).ShouldHaveAnyValidationError().WithErrorMessage("text:PlaceOrderItemOptionsInvalid");
        _validator.TestValidate(tooLong).ShouldHaveAnyValidationError().WithErrorMessage("text:PlaceOrderItemOptionsInvalid");
    }

    /// <summary>A domain line takes no product options.</summary>
    [Fact]
    public void Options_OnADomainLine_AreRefused()
    {
        var command = WithItem(new PlaceOrderItemDto(1, BillingCycle.Annual, "example.com", null, DomainAction.Register, Years: 1,
            Options: [new PlaceOrderOptionDto(1, OptionId: 11)]));

        _validator.TestValidate(command).ShouldHaveAnyValidationError().WithErrorMessage("text:PlaceOrderItemOptionsInvalid");
    }

    /// <summary>Builds a valid signed-in order of one line.</summary>
    /// <param name="item">The line.</param>
    /// <returns>The command.</returns>
    private static PlaceOrderCommand WithItem(PlaceOrderItemDto item) => new(
        null, null, null, null, null, "bank_transfer", [item]);
}
