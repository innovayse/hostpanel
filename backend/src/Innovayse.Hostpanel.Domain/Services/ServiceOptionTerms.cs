namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// The terms of one configurable option a service is created with, as its order line sold it; handed to
/// <see cref="ClientService.CreateOrdered"/>.
/// </summary>
/// <param name="ProductOptionGroupId">The option group answered.</param>
/// <param name="ProductOptionId">The option chosen, or <see langword="null"/> for a quantity or text group that held none.</param>
/// <param name="GroupName">The group's question when it was ordered.</param>
/// <param name="OptionName">The option's name when it was ordered, or <see langword="null"/>.</param>
/// <param name="Quantity">How many units were taken; at least 1.</param>
/// <param name="TextValue">The value typed for a text group, or <see langword="null"/>.</param>
/// <param name="RecurringAmount">What the option adds to every renewal, already part of the service's recurring amount.</param>
public sealed record ServiceOptionTerms(
    int ProductOptionGroupId,
    int? ProductOptionId,
    string GroupName,
    string? OptionName,
    int Quantity,
    string? TextValue,
    decimal RecurringAmount);
