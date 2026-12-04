namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetProductOrderRequirements;

/// <summary>Reads what an order for a product must carry beyond the product and its billing cycle.</summary>
/// <param name="ProductId">The product.</param>
public sealed record GetProductOrderRequirementsQuery(int ProductId);
