using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>A started external sign-in attempt.</summary>
/// <param name="AuthorizationUrl">The provider's address the browser is sent to.</param>
/// <param name="BindingToken">
/// The browser-binding secret. The caller keeps it in an HttpOnly cookie and presents it with the callback; the host keeps
/// only its hash.
/// </param>
public sealed record ExternalSignInStartedDto(string AuthorizationUrl, [property: SecretMember] string BindingToken)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
