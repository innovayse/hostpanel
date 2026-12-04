namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderSshKey;

/// <summary>Checks the SSH public key an order for a virtual server carries against the product's platform.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="SshPublicKey">The key as typed, or <see langword="null"/> for none.</param>
public sealed record ResolveOrderSshKeyQuery(int ProductId, string? SshPublicKey);
