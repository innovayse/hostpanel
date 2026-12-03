namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListLicenceProducts;

/// <summary>Lists the products a licence vendor's reseller account may sell, so a product can be set up from them.</summary>
/// <param name="ServerId">The reseller account.</param>
public sealed record ListLicenceProductsQuery(int ServerId);
