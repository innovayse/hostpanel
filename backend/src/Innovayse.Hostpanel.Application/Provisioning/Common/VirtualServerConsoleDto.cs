using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// A web console session on a virtual server. Whoever opens the address controls the server, so it is a credential: it is answered once,
/// never stored or logged.
/// </summary>
/// <param name="Url">The https address of the console, already checked by the host.</param>
/// <param name="ExpiresAt">When the address stops working; always present and within the host's cap.</param>
public sealed record VirtualServerConsoleDto([property: SecretMember] string Url, DateTimeOffset ExpiresAt)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
