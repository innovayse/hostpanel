namespace Innovayse.Hostpanel.Application.Certificates.Queries.ListCertificateProducts;

/// <summary>Lists the products a certificate authority account sells, so staff can bind a certificate product to one instead of typing its id.</summary>
/// <param name="ServerId">The authority account (a server) whose products are listed. Overlaid from the route.</param>
public sealed record ListCertificateProductsQuery(int ServerId);
