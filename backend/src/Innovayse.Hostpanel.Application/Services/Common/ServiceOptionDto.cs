namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>One configurable option a service runs with, as its order sold it.</summary>
/// <param name="GroupId">The option group answered, as identified when it was ordered.</param>
/// <param name="OptionId">The option chosen, or <see langword="null"/> for a quantity or text group that held none.</param>
/// <param name="GroupName">The group's question when it was ordered.</param>
/// <param name="OptionName">The option's name when it was ordered, or <see langword="null"/>.</param>
/// <param name="Quantity">How many units the service runs with; 1 for every type but a quantity group.</param>
/// <param name="TextValue">The value typed for a text group, or <see langword="null"/>.</param>
/// <param name="RecurringAmount">What the option adds to every renewal, in the service's currency; part of its recurring amount.</param>
public sealed record ServiceOptionDto(
    int GroupId,
    int? OptionId,
    string GroupName,
    string? OptionName,
    int Quantity,
    string? TextValue,
    decimal RecurringAmount);
