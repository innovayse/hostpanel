namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// What a client answered to one <see cref="ProductOptionGroup"/> when ordering a product, as sent: nothing in it is
/// trusted until <see cref="ProductOptionGroup.Answer"/> has checked it against the group.
/// </summary>
/// <param name="GroupId">The group answered.</param>
/// <param name="OptionId">
/// The chosen option: required for a dropdown or radio group, the group's option (or none, for "off") for a checkbox,
/// and optional for a quantity or text group, which hold one option at most.
/// </param>
/// <param name="Quantity">The amount entered; for a quantity group only.</param>
/// <param name="Text">The value typed; for a text group only.</param>
public sealed record ProductOptionAnswer(int GroupId, int? OptionId, int? Quantity, string? Text);
