using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderSshKey;

/// <summary>Resolves the SSH key of an order; see <see cref="ProductSshKeyPolicy.ResolveAsync"/>.</summary>
public sealed class ResolveOrderSshKeyHandler
{
    /// <summary>Knows whether the product's platform needs a key and whether the one given is valid.</summary>
    private readonly ProductSshKeyPolicy _policy;

    /// <summary>Initializes a new instance of <see cref="ResolveOrderSshKeyHandler"/>.</summary>
    /// <param name="policy">Knows whether the product's platform needs a key and whether the one given is valid.</param>
    public ResolveOrderSshKeyHandler(ProductSshKeyPolicy policy)
    {
        _policy = policy;
    }

    /// <summary>Handles <see cref="ResolveOrderSshKeyQuery"/>.</summary>
    /// <param name="query">The product and the key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The canonical key or <see langword="null"/>, or a failure code as the policy documents.</returns>
    public Task<Result<string?>> HandleAsync(ResolveOrderSshKeyQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _policy.ResolveAsync(query.ProductId, query.SshPublicKey, ct);
    }
}
