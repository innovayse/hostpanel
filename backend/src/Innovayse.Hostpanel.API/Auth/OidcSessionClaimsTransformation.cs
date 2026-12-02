using System.Security.Claims;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authentication;

namespace Innovayse.Hostpanel.API.Auth;

/// <summary>
/// Adds this application's roles to a generic OpenID Connect session principal.
/// </summary>
/// <remarks>
/// The provider knows nothing of this product's roles, so they are attached here from the
/// <see cref="ISubjectRoleStore"/>. It acts only on a principal the OIDC sign-in built (identified by its
/// authentication type) and keeps no local copy of the person: the provider's subject is the identifier used throughout.
/// </remarks>
public sealed class OidcSessionClaimsTransformation : IClaimsTransformation
{
    /// <summary>Marker claim type recording that a principal already went through this transformation.</summary>
    private const string MappedClaimType = "hostpanel:mapped";

    /// <summary>The role store whose grants are merged onto the session principal.</summary>
    private readonly ISubjectRoleStore _roles;

    /// <summary>Initializes a new instance of the <see cref="OidcSessionClaimsTransformation"/> class.</summary>
    /// <param name="roles">The role store whose grants are merged onto the session principal.</param>
    public OidcSessionClaimsTransformation(ISubjectRoleStore roles)
    {
        _roles = roles;
    }

    /// <inheritdoc />
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity
            || identity.AuthenticationType != Extensions.OidcAuthenticationRegistration.CookieScheme
            || identity.HasClaim(c => c.Type == MappedClaimType))
        {
            return principal;
        }

        var subject = principal.FindFirst(Innovayse.Hostpanel.Shared.Constants.JwtClaims.Sub)?.Value;
        if (subject is null)
        {
            return principal;
        }

        foreach (var role in await _roles.GetRolesAsync(subject, CancellationToken.None))
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role.ToString()));
        }

        identity.AddClaim(new Claim(MappedClaimType, "1"));
        return principal;
    }
}
