namespace Innovayse.Hostpanel.Application.Products.Queries.FindOfferOwners;

/// <summary>
/// Asks which plugins own an offer among the given products, so another module can tell a plugin's offer from a product
/// of the catalogue without reading the Products table itself.
/// </summary>
/// <param name="ProductIds">The products asked about; an id with no product is skipped.</param>
public sealed record FindOfferOwnersQuery(IReadOnlyList<int> ProductIds);
