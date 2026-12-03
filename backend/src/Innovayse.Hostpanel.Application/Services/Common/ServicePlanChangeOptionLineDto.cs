namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>One configurable option a plan change carries over or drops.</summary>
/// <param name="GroupName">The option group's question.</param>
/// <param name="OptionName">The option chosen, or <see langword="null"/> for a quantity or text group that holds none.</param>
/// <param name="Quantity">How many units; 1 for every type but a quantity group.</param>
/// <param name="TextValue">The value typed for a text group, or <see langword="null"/>.</param>
/// <param name="RecurringAmount">
/// What the option adds to every renewal: on the new plan for a carried option, on the current plan for a dropped one.
/// </param>
public sealed record ServicePlanChangeOptionLineDto(
    string GroupName,
    string? OptionName,
    int Quantity,
    string? TextValue,
    decimal RecurringAmount);
