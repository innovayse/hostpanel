using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>
/// Unit tests for answering a product's option groups when it is ordered: <see cref="ProductOptionGroup.Answer"/>,
/// <see cref="ProductOptionSelection.Resolve"/> and the pricing of the result, <see cref="ChosenProductOption.Price"/>.
/// </summary>
public class ProductOptionSelectionTests
{
    /// <summary>The base currency the fixed modifiers are stated in.</summary>
    private static readonly Currency Usd = Currency.Create("USD", "840", "$", "", 2, 1m, isBase: true);

    /// <summary>A currency worth half a dollar a unit, with no decimals.</summary>
    private static readonly Currency Half = Currency.Create("AMD", "051", "", " ֏", 0, 0.5m, isBase: false);

    /// <summary>A required dropdown (id 1) with Linux (id 11, +$2/month, $5 setup) and Windows (id 12, +10%).</summary>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Os()
    {
        var group = Group(1, "Operating system", ProductOptionType.Dropdown, true, 0, null, null);
        SetId(group.AddOption("Linux", 2m, ProductOptionPriceType.Fixed, 5m, 0), 11);
        SetId(group.AddOption("Windows", 10m, ProductOptionPriceType.Percentage, 0m, 1), 12);
        return group;
    }

    /// <summary>An optional checkbox (id 2) with daily backups (id 21, +$1/month).</summary>
    /// <param name="required">Whether the box must be switched on.</param>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Backups(bool required = false)
    {
        var group = Group(2, "Backups", ProductOptionType.Checkbox, required, 1, null, null);
        SetId(group.AddOption("Daily", 1m, ProductOptionPriceType.Fixed, 0m, 0), 21);
        return group;
    }

    /// <summary>An optional quantity group (id 3) from 0 to 4 extra IPs (id 31, +$1.50/month each, $1 setup each).</summary>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Ips()
    {
        var group = Group(3, "Extra IPs", ProductOptionType.Quantity, false, 2, 0, 4);
        SetId(group.AddOption("IPv4", 1.5m, ProductOptionPriceType.Fixed, 1m, 0), 31);
        return group;
    }

    /// <summary>An optional text group (id 4) for the hostname (id 41, no charge).</summary>
    /// <param name="required">Whether a value must be given.</param>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Hostname(bool required = false)
    {
        var group = Group(4, "Hostname", ProductOptionType.Text, required, 3, null, null);
        SetId(group.AddOption("Hostname", 0m, ProductOptionPriceType.Fixed, 0m, 0), 41);
        return group;
    }

    /// <summary>A dropdown answer names one of the group's options and is snapshotted with its names and prices.</summary>
    [Fact]
    public void Answer_Dropdown_SnapshotsTheOption()
    {
        var choice = Os().Answer(new ProductOptionAnswer(1, 11, null, null));

        Assert.NotNull(choice);
        Assert.Equal(1, choice.GroupId);
        Assert.Equal("Operating system", choice.GroupName);
        Assert.Equal(11, choice.OptionId);
        Assert.Equal("Linux", choice.OptionName);
        Assert.Equal(1, choice.Quantity);
        Assert.Equal("Linux", choice.Value);
        Assert.Equal(2m, choice.PriceModifier);
        Assert.Equal(5m, choice.SetupFeeModifier);
    }

    /// <summary>A dropdown answer with no option, an option of another group, or a quantity is refused.</summary>
    /// <param name="optionId">The option named.</param>
    /// <param name="quantity">The amount sent.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(99, null)]
    [InlineData(11, 2)]
    public void Answer_Dropdown_RefusesAMalformedAnswer(int? optionId, int? quantity)
    {
        var ex = Assert.Throws<DomainRuleException>(() => Os().Answer(new ProductOptionAnswer(1, optionId, quantity, null)));

        Assert.Equal(ProductsErrors.ProductOptionAnswerInvalid, ex.Code);
    }

    /// <summary>An answer that names another group is refused.</summary>
    [Fact]
    public void Answer_RefusesAnAnswerForAnotherGroup() =>
        Assert.Throws<DomainRuleException>(() => Os().Answer(new ProductOptionAnswer(2, 11, null, null)));

    /// <summary>A checkbox left off takes nothing; switched on takes its option.</summary>
    [Fact]
    public void Answer_Checkbox_OffTakesNothingOnTakesTheOption()
    {
        Assert.Null(Backups().Answer(new ProductOptionAnswer(2, null, null, null)));
        Assert.Equal(21, Backups().Answer(new ProductOptionAnswer(2, 21, null, null))!.OptionId);
    }

    /// <summary>A required checkbox must be switched on.</summary>
    [Fact]
    public void Answer_RequiredCheckbox_RefusesOff() =>
        Assert.Throws<DomainRuleException>(() => Backups(required: true).Answer(new ProductOptionAnswer(2, null, null, null)));

    /// <summary>A quantity within the range takes that many units; zero takes nothing.</summary>
    [Fact]
    public void Answer_Quantity_TakesTheAmount()
    {
        Assert.Equal(3, Ips().Answer(new ProductOptionAnswer(3, null, 3, null))!.Quantity);
        Assert.Null(Ips().Answer(new ProductOptionAnswer(3, null, 0, null)));
    }

    /// <summary>A quantity outside the range, or none at all, is refused.</summary>
    /// <param name="quantity">The amount sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(5)]
    public void Answer_Quantity_RefusesOutOfRange(int? quantity) =>
        Assert.Throws<DomainRuleException>(() => Ips().Answer(new ProductOptionAnswer(3, null, quantity, null)));

    /// <summary>A text answer is trimmed; a blank one takes nothing.</summary>
    [Fact]
    public void Answer_Text_TrimsAndSkipsBlank()
    {
        Assert.Equal("srv1.example.com", Hostname().Answer(new ProductOptionAnswer(4, null, null, "  srv1.example.com "))!.Text);
        Assert.Null(Hostname().Answer(new ProductOptionAnswer(4, null, null, "   ")));
    }

    /// <summary>A required text group needs a value.</summary>
    [Fact]
    public void Answer_RequiredText_RefusesBlank() =>
        Assert.Throws<DomainRuleException>(() => Hostname(required: true).Answer(new ProductOptionAnswer(4, null, null, " ")));

    /// <summary>A text too long or holding control characters is refused.</summary>
    /// <param name="text">The value sent.</param>
    [Theory]
    [InlineData("line\nbreak")]
    [InlineData("tab\there")]
    public void Answer_Text_RefusesControlCharacters(string text) =>
        Assert.Throws<DomainRuleException>(() => Hostname().Answer(new ProductOptionAnswer(4, null, null, text)));

    /// <summary>A text longer than the limit is refused.</summary>
    [Fact]
    public void Answer_Text_RefusesOverlong() =>
        Assert.Throws<DomainRuleException>(() => Hostname().Answer(
            new ProductOptionAnswer(4, null, null, new string('a', ChosenProductOption.TextMaxLength + 1))));

    /// <summary>Resolve returns the choices in the groups' display order, skipping answers that take nothing.</summary>
    [Fact]
    public void Resolve_ReturnsChoicesInDisplayOrder()
    {
        var chosen = ProductOptionSelection.Resolve(
            [Ips(), Backups(), Os()],
            [new ProductOptionAnswer(3, null, 2, null), new ProductOptionAnswer(1, 12, null, null), new ProductOptionAnswer(2, null, null, null)]);

        Assert.Equal(new[] { 1, 3 }, chosen.Select(c => c.GroupId));
    }

    /// <summary>A required group left unanswered refuses the whole selection.</summary>
    [Fact]
    public void Resolve_RefusesAMissingRequiredGroup()
    {
        var ex = Assert.Throws<DomainRuleException>(() => ProductOptionSelection.Resolve([Os(), Backups()], []));

        Assert.Equal(ProductsErrors.ProductOptionAnswerInvalid, ex.Code);
    }

    /// <summary>An answer for a group the product does not offer is refused.</summary>
    [Fact]
    public void Resolve_RefusesAnUnknownGroup() =>
        Assert.Throws<DomainRuleException>(() => ProductOptionSelection.Resolve(
            [Backups()], [new ProductOptionAnswer(99, null, null, null)]));

    /// <summary>A group with no option is not offered, so it may not be answered and is never required.</summary>
    [Fact]
    public void Resolve_IgnoresEmptyGroupsAndRefusesAnswersToThem()
    {
        var empty = Group(5, "Empty", ProductOptionType.Dropdown, true, 0, null, null);

        Assert.Empty(ProductOptionSelection.Resolve([empty], []));
        Assert.Throws<DomainRuleException>(() => ProductOptionSelection.Resolve([empty], [new ProductOptionAnswer(5, null, null, null)]));
    }

    /// <summary>A group answered twice is refused.</summary>
    [Fact]
    public void Resolve_RefusesAGroupAnsweredTwice() =>
        Assert.Throws<DomainRuleException>(() => ProductOptionSelection.Resolve(
            [Backups()], [new ProductOptionAnswer(2, 21, null, null), new ProductOptionAnswer(2, null, null, null)]));

    /// <summary>More answers than the limit are refused before any is looked at.</summary>
    [Fact]
    public void Resolve_RefusesTooManyAnswers()
    {
        var answers = Enumerable.Range(1, ProductOptionSelection.MaxAnswers + 1)
            .Select(i => new ProductOptionAnswer(i, null, null, null))
            .ToList();

        Assert.Throws<DomainRuleException>(() => ProductOptionSelection.Resolve([], answers));
    }

    /// <summary>A fixed modifier is a monthly amount: an annual cycle pays twelve months of it, the setup fee once.</summary>
    [Fact]
    public void Price_Fixed_ScalesByCycleMonths()
    {
        var choice = Os().Answer(new ProductOptionAnswer(1, 11, null, null))!;

        var charge = choice.Price(100m, BillingCycle.Annual, Usd, Usd);

        Assert.Equal(new ProductOptionCharge(24m, 5m), charge);
    }

    /// <summary>A fixed modifier is converted from the base currency into the order's.</summary>
    [Fact]
    public void Price_Fixed_ConvertsToTheOrderCurrency()
    {
        var choice = Os().Answer(new ProductOptionAnswer(1, 11, null, null))!;

        var charge = choice.Price(200m, BillingCycle.Monthly, Usd, Half);

        Assert.Equal(new ProductOptionCharge(4m, 10m), charge);
    }

    /// <summary>A quantity multiplies both the recurring and the setup amount.</summary>
    [Fact]
    public void Price_Quantity_MultipliesByTheAmount()
    {
        var choice = Ips().Answer(new ProductOptionAnswer(3, null, 3, null))!;

        var charge = choice.Price(10m, BillingCycle.Quarterly, Usd, Usd);

        Assert.Equal(new ProductOptionCharge(13.5m, 3m), charge);
    }

    /// <summary>A percentage modifier is a share of the product's price for the cycle, already in the order's currency.</summary>
    [Fact]
    public void Price_Percentage_IsAShareOfTheCyclePrice()
    {
        var choice = Os().Answer(new ProductOptionAnswer(1, 12, null, null))!;

        var charge = choice.Price(123.45m, BillingCycle.Annual, Usd, Usd);

        Assert.Equal(new ProductOptionCharge(12.35m, 0m), charge);
    }

    /// <summary>A text option carries no price.</summary>
    [Fact]
    public void Price_Text_IsFree()
    {
        var choice = Hostname().Answer(new ProductOptionAnswer(4, null, null, "srv1"))!;

        Assert.Equal(new ProductOptionCharge(0m, 0m), choice.Price(50m, BillingCycle.Monthly, Usd, Usd));
    }

    /// <summary>Builds a group with a set id.</summary>
    /// <param name="id">The group id.</param>
    /// <param name="name">The group name.</param>
    /// <param name="type">The group type.</param>
    /// <param name="required">Whether the group must be answered.</param>
    /// <param name="order">The display order.</param>
    /// <param name="min">Least amount, for a quantity group.</param>
    /// <param name="max">Most amount, for a quantity group.</param>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Group(int id, string name, ProductOptionType type, bool required, int order, int? min, int? max)
    {
        var group = ProductOptionGroup.Create(7, name, type, required, order, min, max);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(group, id);
        return group;
    }

    /// <summary>Sets an option's id, as saving it would.</summary>
    /// <param name="option">The option.</param>
    /// <param name="id">The id to set.</param>
    private static void SetId(ProductOption option, int id) =>
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(option, id);
}
