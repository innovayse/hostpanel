using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>The root password of a virtual server, answered once after a rebuild or a reset. It is never stored or logged.</summary>
/// <param name="Password">The new root password: the one the platform generated, or else the one the host set.</param>
public sealed record VirtualServerPasswordDto([property: SecretMember] string Password)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
