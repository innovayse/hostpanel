namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to move a provisioned hosting service account to another package on the provider.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="ProvisioningRef">Provider-assigned reference for the account.</param>
/// <param name="NewPackage">The name of the new hosting package to assign.</param>
public record ChangeAccountPackageOrder(int ServiceId, string ProvisioningRef, string NewPackage)
{
    /// <summary>
    /// Gets the per product choices the operator stored on the product the account moves to, the same as on a create, or
    /// <see langword="null"/> when the product has none. Never a secret.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ProductOptions { get; init; }
}
