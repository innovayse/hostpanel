using Innovayse.Hostpanel.Domain.Products;

namespace Innovayse.Hostpanel.Domain.Orders;

/// <summary>A chosen option with what it costs on its order line, handed to <see cref="Order.AddItem"/>.</summary>
/// <param name="Choice">The option checked against its group.</param>
/// <param name="Charge">Its recurring and setup amounts in the order's currency, after any discount.</param>
public sealed record OrderOptionLine(ChosenProductOption Choice, ProductOptionCharge Charge);
