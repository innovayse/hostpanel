using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Orders;

/// <summary>
/// One configurable option chosen on an <see cref="OrderItem"/>, snapshotted with its names and the amounts it was
/// priced at, so a later change to the catalogue does not change what the order sold. Stored in the
/// <c>OrderItemOptions</c> table.
/// </summary>
/// <remarks>
/// The ids of the group and option are kept for reference only, with no foreign key: an admin may still remove an
/// option from the catalogue after it was sold, and the order line keeps the names it was sold under.
/// </remarks>
public sealed class OrderItemOption : BaseEntity
{
    /// <summary>Gets the FK to the order line the option was chosen on.</summary>
    public int OrderItemId { get; private set; }

    /// <summary>Gets the option group answered, as it was identified at ordering time.</summary>
    public int ProductOptionGroupId { get; private set; }

    /// <summary>Gets the option chosen, or <see langword="null"/> for a quantity or text group that held none.</summary>
    public int? ProductOptionId { get; private set; }

    /// <summary>Gets the group's question at ordering time.</summary>
    public string GroupName { get; private set; } = string.Empty;

    /// <summary>Gets the chosen option's name at ordering time, or <see langword="null"/> when there was none.</summary>
    public string? OptionName { get; private set; }

    /// <summary>Gets how many units were taken; 1 for every type but a quantity group.</summary>
    public int Quantity { get; private set; }

    /// <summary>Gets the value the client typed for a text group; otherwise <see langword="null"/>.</summary>
    public string? TextValue { get; private set; }

    /// <summary>Gets what the option adds to the line every billing cycle, in the order's currency.</summary>
    public decimal RecurringAmount { get; private set; }

    /// <summary>Gets what the option charged once with the first payment, in the order's currency.</summary>
    public decimal SetupAmount { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private OrderItemOption() { }

    /// <summary>Snapshots a chosen option at the amounts it was priced at. Called by <see cref="OrderItem"/> only.</summary>
    /// <param name="choice">The checked choice.</param>
    /// <param name="charge">What it costs on the line, in the order's currency.</param>
    /// <returns>A new option row, with no id until the order is saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An amount is negative.</exception>
    internal static OrderItemOption Create(ChosenProductOption choice, ProductOptionCharge charge)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentOutOfRangeException.ThrowIfNegative(charge.Recurring);
        ArgumentOutOfRangeException.ThrowIfNegative(charge.Setup);

        return new OrderItemOption
        {
            ProductOptionGroupId = choice.GroupId,
            ProductOptionId = choice.OptionId,
            GroupName = choice.GroupName,
            OptionName = choice.OptionName,
            Quantity = choice.Quantity,
            TextValue = choice.Text,
            RecurringAmount = charge.Recurring,
            SetupAmount = charge.Setup,
        };
    }
}
