namespace Innovayse.Hostpanel.Shared.Settings;

/// <summary>
/// The settings of the generic OpenID Connect browser sign-in (<c>Auth:Provider=oidc</c>), bound from the
/// <c>Auth</c> section. The authority and client id are not repeated here: they come from <see cref="SsoOptions"/>
/// (<c>Sso:Authority</c>, <c>Sso:ClientId</c>) and the expected issuer from <c>Auth:BearerIssuer</c>, so switching
/// provider changes no existing key.
/// </summary>
public sealed class OidcClientOptions
{
    /// <summary>The configuration section these options bind from.</summary>
    public const string SectionName = "Auth";

    /// <summary>The application name the session cookie is named after; falls back to <c>hostpanel</c>.</summary>
    public string? AppName { get; init; }

    /// <summary>This client's secret at the provider (<c>Auth:ClientSecret</c>); sent on the code exchange.</summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// The provider's browser-facing base address when it differs from <c>Sso:Authority</c> (which the API itself calls):
    /// the authorization and end-session endpoints are rebased onto it. Empty means the same address.
    /// </summary>
    public string? PublicAuthority { get; init; }

    /// <summary>The exact issuer the provider stamps into its tokens (<c>Auth:BearerIssuer</c>); ID tokens and logout tokens must carry it.</summary>
    public string? BearerIssuer { get; init; }

    /// <summary>
    /// Whether the provider's discovery document and keys must be fetched over HTTPS (<c>Auth:BearerRequireHttpsMetadata</c>).
    /// Off by default, like the bearer scheme: <c>Sso:Authority</c> is usually the provider's address on the private
    /// network (for example <c>http://sso:8080</c>), where TLS ends at the proxy. Turn it on when the authority is reached
    /// over the public internet.
    /// </summary>
    public bool BearerRequireHttpsMetadata { get; init; }

    /// <summary>The scopes requested, space separated (<c>Auth:Scopes</c>); defaults to <c>openid profile email</c>.</summary>
    public string Scopes { get; init; } = "openid profile email";

    /// <summary>
    /// Optional name of an ID-token claim that carries the provider's own role list (<c>Auth:RolesClaim</c>, for example
    /// <c>roles</c> or <c>groups</c>). Its values are copied onto the session principal under the same claim type for
    /// display and plugins only: this product's authorization roles always come from its own role store, never from the provider.
    /// </summary>
    public string? RolesClaim { get; init; }

    /// <summary>Further audiences a back-channel logout token may be addressed to besides the client id.</summary>
    public string[] AdditionalLogoutAudiences { get; init; } = [];

    /// <summary>How long a browser session lasts, in days, counted from sign-in; it is not extended by activity.</summary>
    public int SessionDays { get; init; } = 30;
}
