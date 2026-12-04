using System.Text;
using Innovayse.Hostpanel.Application.Auth.Common.Enums;
using Innovayse.Hostpanel.Shared.Models.Interfaces;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The end of a successful external sign-in callback.</summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="ProviderKey">The provider key.</param>
/// <param name="ReturnPath">The validated local path the attempt asked to return to, or <see langword="null"/>.</param>
/// <param name="AccessToken">The access token for <see cref="ExternalSignInOutcome.SignedIn"/>; otherwise <see langword="null"/>.</param>
/// <param name="ExpiresIn">The token lifetime in seconds for <see cref="ExternalSignInOutcome.SignedIn"/>.</param>
/// <param name="PendingToken">The second-factor pending token for <see cref="ExternalSignInOutcome.TwoFactorRequired"/>.</param>
public sealed record ExternalSignInCompletedDto(
    ExternalSignInOutcome Outcome,
    string ProviderKey,
    string? ReturnPath,
    [property: SecretMember] string? AccessToken,
    int? ExpiresIn,
    [property: SecretMember] string? PendingToken) : ISessionGrant
{
    /// <inheritdoc/>
    string? ISessionGrant.SessionToken => AccessToken;

    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
