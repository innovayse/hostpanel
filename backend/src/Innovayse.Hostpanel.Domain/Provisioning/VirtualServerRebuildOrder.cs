using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to reinstall a provisioned virtual server from an image, which erases its disk.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="ProvisioningRef">The platform's reference for the server.</param>
/// <param name="ImageId">The id of the image to install, as the platform lists it.</param>
/// <param name="RootPassword">The root or administrator password the rebuilt server is to have.</param>
public record VirtualServerRebuildOrder(
    int ServiceId, string ProvisioningRef, string ImageId, [property: SecretMember] string RootPassword)
{
    /// <summary>
    /// Gets the public key to authorize for the root user after the rebuild, or <see langword="null"/> for none. A rebuild erases the
    /// keys the earlier install had, so the service's key is sent again.
    /// </summary>
    public string? SshPublicKey { get; init; }

    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    protected virtual bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
