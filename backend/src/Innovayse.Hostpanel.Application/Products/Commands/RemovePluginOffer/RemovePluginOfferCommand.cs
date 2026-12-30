namespace Innovayse.Hostpanel.Application.Products.Commands.RemovePluginOffer;

/// <summary>Stops selling a plugin's offer: its product is retired, never deleted.</summary>
/// <param name="ProductId">The product of the offer.</param>
public sealed record RemovePluginOfferCommand(int ProductId);
