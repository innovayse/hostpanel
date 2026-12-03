using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to create a virtual server for a service on a virtual server platform.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="Name">
/// The name of the virtual server on the platform, also its host name. The host chooses and stores it before the first call, so a retry
/// of the same create sends the same name, which is what makes the create idempotent.
/// </param>
/// <param name="Plan">The plan that sizes the server, as the platform names it.</param>
/// <param name="ImageId">The id of the image to install, or <see cref="NoImage"/> when the product names none.</param>
/// <param name="RootPassword">The initial password of the root or administrator user.</param>
/// <param name="ClientId">The platform client the server belongs to; a plugin sees it only as a per plugin reference.</param>
/// <param name="ClientEmail">The client's contact e-mail, or <see langword="null"/> when none is known.</param>
/// <param name="ClientName">The client's display name.</param>
public record VirtualServerProvisionOrder(
    int ServiceId,
    string Name,
    string Plan,
    string ImageId,
    [property: SecretMember] string RootPassword,
    int ClientId,
    [property: SecretMember] string? ClientEmail,
    [property: SecretMember] string ClientName)
{
    /// <summary>The image id sent when the product does not name an image; the platform answers whether it can create a server without one.</summary>
    public const string NoImage = "";

    /// <summary>
    /// Gets the id of the location to create the server in, as the platform's location catalogue lists it, or
    /// <see langword="null"/> when none is chosen and the plugin uses its own default.
    /// </summary>
    public string? LocationId { get; init; }

    /// <summary>
    /// Gets the canonical SSH public key to authorize for the root user, or <see langword="null"/> for none. Never
    /// <see langword="null"/> for a platform whose plugin requires one. A public key is not a secret.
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
