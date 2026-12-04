using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// One configurable option a <see cref="ClientService"/> runs with, such as extra disk space or a dedicated IP, kept
/// with the names and the recurring amount it was sold at. Stored in the <c>ServiceOptions</c> table.
/// </summary>
/// <remarks>
/// The ids of the group and option are kept for reference only, with no foreign key: an option may be removed from the
/// catalogue while services still run with it, and the service keeps what it was sold.
/// </remarks>
public sealed class ServiceOption : BaseEntity
{
    /// <summary>The longest group or option name, matching the catalogue's own limit.</summary>
    public const int NameMaxLength = 120;

    /// <summary>The longest text value, matching what an order accepts.</summary>
    public const int TextMaxLength = 255;

    /// <summary>Gets the FK to the service.</summary>
    public int ClientServiceId { get; private set; }

    /// <summary>Gets the option group answered.</summary>
    public int ProductOptionGroupId { get; private set; }

    /// <summary>Gets the option chosen, or <see langword="null"/> for a quantity or text group that held none.</summary>
    public int? ProductOptionId { get; private set; }

    /// <summary>Gets the group's question when it was ordered.</summary>
    public string GroupName { get; private set; } = string.Empty;

    /// <summary>Gets the option's name when it was ordered, or <see langword="null"/>.</summary>
    public string? OptionName { get; private set; }

    /// <summary>Gets how many units the service runs with; 1 for every type but a quantity group.</summary>
    public int Quantity { get; private set; }

    /// <summary>Gets the value typed for a text group, or <see langword="null"/>.</summary>
    public string? TextValue { get; private set; }

    /// <summary>Gets what the option adds to every renewal; already part of <see cref="ClientService.RecurringAmount"/>.</summary>
    public decimal RecurringAmount { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private ServiceOption() { }

    /// <summary>Builds the row from the terms it was sold on. Called by <see cref="ClientService"/> only.</summary>
    /// <param name="terms">The option's terms.</param>
    /// <returns>A new row, with no id until the service is saved.</returns>
    /// <exception cref="ArgumentException">A name is blank or too long, or the text too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The quantity is below 1 or the amount negative.</exception>
    internal static ServiceOption Create(ServiceOptionTerms terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.GroupName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(terms.GroupName.Length, NameMaxLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(terms.OptionName?.Length ?? 0, NameMaxLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(terms.TextValue?.Length ?? 0, TextMaxLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(terms.Quantity, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(terms.RecurringAmount);

        return new ServiceOption
        {
            ProductOptionGroupId = terms.ProductOptionGroupId,
            ProductOptionId = terms.ProductOptionId,
            GroupName = terms.GroupName,
            OptionName = terms.OptionName,
            Quantity = terms.Quantity,
            TextValue = terms.TextValue,
            RecurringAmount = terms.RecurringAmount,
        };
    }
}
