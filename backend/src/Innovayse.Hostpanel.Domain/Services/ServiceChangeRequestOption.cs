using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// One configurable option of a plan change request: either carried over to the new plan at its price, or dropped
/// because the new plan does not offer it. Fixed when the request is made, so the client, staff and the completion all
/// see the same options. Stored in the <c>ServiceChangeRequestOptions</c> table.
/// </summary>
public sealed class ServiceChangeRequestOption : BaseEntity
{
    /// <summary>Gets the FK to the request.</summary>
    public int ServiceChangeRequestId { get; private set; }

    /// <summary>Gets whether the option is carried over (<see langword="true"/>) or dropped.</summary>
    public bool IsCarried { get; private set; }

    /// <summary>Gets the option group: the new plan's for a carried option, the old plan's for a dropped one.</summary>
    public int ProductOptionGroupId { get; private set; }

    /// <summary>Gets the option chosen, or <see langword="null"/> for a quantity or text group that holds none.</summary>
    public int? ProductOptionId { get; private set; }

    /// <summary>Gets the group's question.</summary>
    public string GroupName { get; private set; } = string.Empty;

    /// <summary>Gets the option's name, or <see langword="null"/>.</summary>
    public string? OptionName { get; private set; }

    /// <summary>Gets how many units; 1 for every type but a quantity group.</summary>
    public int Quantity { get; private set; }

    /// <summary>Gets the value typed for a text group, or <see langword="null"/>.</summary>
    public string? TextValue { get; private set; }

    /// <summary>
    /// Gets what the option adds to every renewal: on the new plan for a carried option, on the old plan for a dropped one.
    /// </summary>
    public decimal RecurringAmount { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private ServiceChangeRequestOption() { }

    /// <summary>Records an option carried over to the new plan.</summary>
    /// <param name="terms">The option's terms on the new plan.</param>
    /// <returns>A new row, with no id until the request is saved.</returns>
    internal static ServiceChangeRequestOption Carried(ServiceOptionTerms terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentOutOfRangeException.ThrowIfNegative(terms.RecurringAmount);

        return new ServiceChangeRequestOption
        {
            IsCarried = true,
            ProductOptionGroupId = terms.ProductOptionGroupId,
            ProductOptionId = terms.ProductOptionId,
            GroupName = terms.GroupName,
            OptionName = terms.OptionName,
            Quantity = terms.Quantity,
            TextValue = terms.TextValue,
            RecurringAmount = terms.RecurringAmount,
        };
    }

    /// <summary>Records an option the new plan does not offer.</summary>
    /// <param name="option">The option as the service runs with it now.</param>
    /// <returns>A new row, with no id until the request is saved.</returns>
    internal static ServiceChangeRequestOption Dropped(ServiceOption option)
    {
        ArgumentNullException.ThrowIfNull(option);

        return new ServiceChangeRequestOption
        {
            IsCarried = false,
            ProductOptionGroupId = option.ProductOptionGroupId,
            ProductOptionId = option.ProductOptionId,
            GroupName = option.GroupName,
            OptionName = option.OptionName,
            Quantity = option.Quantity,
            TextValue = option.TextValue,
            RecurringAmount = option.RecurringAmount,
        };
    }

    /// <summary>The terms the service runs a carried option on after the change.</summary>
    /// <returns>The option's terms.</returns>
    public ServiceOptionTerms ToTerms() =>
        new(ProductOptionGroupId, ProductOptionId, GroupName, OptionName, Quantity, TextValue, RecurringAmount);
}
