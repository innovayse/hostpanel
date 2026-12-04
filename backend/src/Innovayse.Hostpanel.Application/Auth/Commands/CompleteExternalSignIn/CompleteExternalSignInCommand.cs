using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Auth.Commands.CompleteExternalSignIn;

/// <summary>
/// The provider's callback, relayed by the client portal's server: every callback value by name and the binding secret
/// from the starting browser's cookie.
/// </summary>
/// <param name="ProviderKey">The provider key from the route.</param>
/// <param name="Parameters">The callback's query or form values, including <c>state</c> and <c>code</c>.</param>
/// <param name="BindingToken">The browser-binding secret, or <see langword="null"/> when the browser sent no cookie.</param>
public sealed record CompleteExternalSignInCommand(
    string? ProviderKey,
    [property: SecretMember] IReadOnlyDictionary<string, string>? Parameters,
    [property: SecretMember] string? BindingToken)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
