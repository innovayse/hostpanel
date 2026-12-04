using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// What happens to a service's configurable options when it moves to another plan: the options the new plan offers
/// too are carried over at the new plan's prices, the others are dropped.
/// </summary>
/// <remarks>
/// <para>
/// Option groups belong to one product, so their ids differ between plans. The stable key a group has across products is
/// its name (the question the client answered), compared trimmed and case-insensitively; within a matched group a list
/// or checkbox option is matched by its name the same way. A quantity group is carried with the same unit count when the
/// new group's range allows it, a text group with the same value.
/// </para>
/// <para>
/// A carried option is answered through <see cref="ProductOptionGroup.Answer"/> and priced through
/// <see cref="ChosenProductOption.Price"/>, so it is re-priced exactly as an order of the new plan would price it.
/// </para>
/// </remarks>
/// <param name="Carried">The options the service keeps, with the new plan's group, option and recurring amount.</param>
/// <param name="Dropped">The options the new plan does not offer, as the service runs with them now.</param>
public sealed record ServiceOptionCarryOver(IReadOnlyList<ServiceOptionTerms> Carried, IReadOnlyList<ServiceOption> Dropped)
{
    /// <summary>Gets what the carried options add to every renewal of the new plan.</summary>
    public decimal CarriedAmount => Carried.Sum(o => o.RecurringAmount);

    /// <summary>Works out which options carry over to the new plan and what each costs there.</summary>
    /// <param name="current">The options the service runs with now.</param>
    /// <param name="targetGroups">The new plan's option groups, with their options.</param>
    /// <param name="planPrice">The new plan's price for the service's cycle in <paramref name="currency"/>; a percentage option is a share of it.</param>
    /// <param name="cycle">The service's billing cycle.</param>
    /// <param name="baseCurrency">The platform's base currency, which fixed option prices are kept in.</param>
    /// <param name="currency">The client's billing currency.</param>
    /// <returns>The carried and the dropped options.</returns>
    public static ServiceOptionCarryOver Plan(
        IReadOnlyCollection<ServiceOption> current,
        IReadOnlyCollection<ProductOptionGroup> targetGroups,
        decimal planPrice,
        BillingCycle cycle,
        Currency baseCurrency,
        Currency currency)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(targetGroups);
        ArgumentNullException.ThrowIfNull(baseCurrency);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentOutOfRangeException.ThrowIfNegative(planPrice);

        // Only groups that hold options are offered with a product (see ProductOptionSelection.Resolve).
        var offered = targetGroups.Where(g => g.Options.Count > 0).ToList();
        var carried = new List<ServiceOptionTerms>(current.Count);
        var dropped = new List<ServiceOption>();
        var usedGroups = new HashSet<int>();

        foreach (var option in current)
        {
            var group = offered.FirstOrDefault(g => !usedGroups.Contains(g.Id) && SameName(g.Name, option.GroupName));
            var answer = group is null ? null : AnswerFor(group, option);
            var choice = answer is null ? null : group!.Answer(answer);
            if (choice is null)
            {
                dropped.Add(option);
                continue;
            }

            usedGroups.Add(group!.Id);
            var charge = choice.Price(planPrice, cycle, baseCurrency, currency);
            carried.Add(new ServiceOptionTerms(
                choice.GroupId, choice.OptionId, choice.GroupName, choice.OptionName, choice.Quantity, choice.Text, charge.Recurring));
        }

        return new ServiceOptionCarryOver(carried, dropped);
    }

    /// <summary>Builds the answer the new group would need to give the service the same option, if it can.</summary>
    /// <param name="group">The new plan's group of the same name.</param>
    /// <param name="option">The option the service runs with now.</param>
    /// <returns>The answer, or <see langword="null"/> when the new group cannot hold the option.</returns>
    private static ProductOptionAnswer? AnswerFor(ProductOptionGroup group, ServiceOption option)
    {
        switch (group.Type)
        {
            case ProductOptionType.Dropdown or ProductOptionType.Radio or ProductOptionType.Checkbox:
                var match = option.OptionName is null || option.TextValue is not null
                    ? null
                    : group.Options.FirstOrDefault(o => SameName(o.Name, option.OptionName));
                return match is null ? null : new ProductOptionAnswer(group.Id, match.Id, null, null);

            case ProductOptionType.Quantity:
                var fits = option.TextValue is null
                    && option.Quantity >= (group.MinQuantity ?? 0)
                    && option.Quantity <= (group.MaxQuantity ?? int.MaxValue);
                return fits ? new ProductOptionAnswer(group.Id, null, option.Quantity, null) : null;

            case ProductOptionType.Text:
                return option.TextValue is null ? null : new ProductOptionAnswer(group.Id, null, null, option.TextValue);

            default:
                return null;
        }
    }

    /// <summary>Compares two catalogue names the way a carried option is matched.</summary>
    /// <param name="left">One name.</param>
    /// <param name="right">The other name.</param>
    /// <returns><see langword="true"/> when they are the same name.</returns>
    private static bool SameName(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
