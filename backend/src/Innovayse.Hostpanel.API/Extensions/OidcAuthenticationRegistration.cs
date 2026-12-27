using System.Security.Claims;
using Innovayse.Hostpanel.API.Auth;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Innovayse.Hostpanel.API.Extensions;

/// <summary>
/// Registers the generic OpenID Connect browser sign-in (<c>Auth:Provider=oidc</c>): an authorization-code flow with PKCE
/// against whatever provider <c>Sso:Authority</c> points at (discovery document), ending in a server-side cookie session.
/// Nothing here is specific to one provider; it compiles and runs in every build.
/// </summary>
public static class OidcAuthenticationRegistration
{
    /// <summary>The cookie scheme holding the session; also the authentication type of the session principal.</summary>
    public const string CookieScheme = "HostpanelOidcSession";

    /// <summary>The OpenID Connect scheme that challenges (sends the browser to the provider) and handles the callback.</summary>
    public const string ChallengeScheme = "HostpanelOidc";

    /// <summary>The policy scheme that picks bearer or cookie per request.</summary>
    public const string SelectorScheme = "HostpanelSelector";

    /// <summary>The route the provider returns the authorization code to; the same route the sign-in has always used.</summary>
    public const string CallbackPath = "/api/auth/callback";

    /// <summary>The claims copied from the provider's tokens onto the session principal.</summary>
    private static readonly string[] CopiedClaims =
        [JwtClaims.Sub, "sid", JwtClaims.Email, JwtClaims.Name, "email_verified", JwtClaims.Locale];

    /// <summary>Gets the session cookie's name for this configuration.</summary>
    /// <param name="configuration">Host configuration.</param>
    /// <returns>The <c>__Host-</c> prefixed cookie name.</returns>
    public static string CookieNameFor(IConfiguration configuration)
    {
        var app = configuration.GetSection(OidcClientOptions.SectionName).Get<OidcClientOptions>()?.AppName;
        return $"__Host-{(string.IsNullOrWhiteSpace(app) ? "hostpanel" : app)}_oidc";
    }

    /// <summary>Adds the cookie session, the OpenID Connect handler and the claims transformation.</summary>
    /// <param name="services">The container.</param>
    /// <param name="configuration">Host configuration.</param>
    public static void AddHostpanelOidcSessions(this IServiceCollection services, IConfiguration configuration)
    {
        var sso = configuration.GetSection(SsoOptions.SectionName).Get<SsoOptions>() ?? new SsoOptions();
        var oidc = configuration.GetSection(OidcClientOptions.SectionName).Get<OidcClientOptions>() ?? new OidcClientOptions();
        if (string.IsNullOrWhiteSpace(oidc.ClientSecret))
        {
            throw new InvalidOperationException(
                "Auth:Provider is 'oidc', so Auth:ClientSecret must be set: it authenticates this client on the code exchange.");
        }

        var lifetime = TimeSpan.FromDays(Math.Max(1, oidc.SessionDays));
        var authority = sso.Authority!.TrimEnd('/');
        var publicAuthority = string.IsNullOrWhiteSpace(oidc.PublicAuthority) ? authority : oidc.PublicAuthority.TrimEnd('/');

        services.AddOptions<OidcClientOptions>().Bind(configuration.GetSection(OidcClientOptions.SectionName));
        services.AddOptions<SsoOptions>().Bind(configuration.GetSection(SsoOptions.SectionName));
        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new OidcSessionTicketStore(
            sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<TimeProvider>(), lifetime));
        services.AddSingleton<OidcLogoutTokenValidator>();

        services.AddAuthentication()
            .AddCookie(CookieScheme, opts =>
            {
                opts.Cookie.Name = CookieNameFor(configuration);
                opts.Cookie.Path = "/";
                opts.Cookie.HttpOnly = true;
                opts.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                opts.Cookie.SameSite = SameSiteMode.Lax;
                opts.ExpireTimeSpan = lifetime;
                opts.SlidingExpiration = false;

                // An API: a missing or refused session is a status code, never a redirect to a login page.
                opts.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                opts.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(ChallengeScheme, opts =>
            {
                opts.SignInScheme = CookieScheme;
                opts.Authority = authority;
                opts.MetadataAddress = authority + "/.well-known/openid-configuration";
                opts.RequireHttpsMetadata = oidc.BearerRequireHttpsMetadata;
                opts.ClientId = sso.ClientId;
                opts.ClientSecret = oidc.ClientSecret;
                opts.ResponseType = OpenIdConnectResponseType.Code;
                opts.ResponseMode = OpenIdConnectResponseMode.Query;
                opts.UsePkce = true;
                opts.CallbackPath = CallbackPath;
                opts.MapInboundClaims = false;
                opts.GetClaimsFromUserInfoEndpoint = false;
                opts.SaveTokens = false;
                opts.NonceCookie.SameSite = SameSiteMode.Lax;
                opts.CorrelationCookie.SameSite = SameSiteMode.Lax;

                opts.Scope.Clear();
                foreach (var scope in oidc.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    opts.Scope.Add(scope);
                }

                opts.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = JwtClaims.Name,
                    RoleClaimType = ClaimTypes.Role,

                    // The provider may be addressed internally by the API, so its discovery issuer can differ from the
                    // one stamped into tokens; the configured issuer is authoritative when given.
                    ValidIssuer = string.IsNullOrWhiteSpace(oidc.BearerIssuer) ? null : oidc.BearerIssuer,
                    ValidateIssuer = true,
                };

                opts.Events = new OpenIdConnectEvents
                {
                    OnRedirectToIdentityProvider = ctx =>
                    {
                        // The optional sign-in hints the login route stores on the challenge.
                        foreach (var hint in new[] { "prompt", "login_hint" })
                        {
                            if (ctx.Properties.Items.TryGetValue(hint, out var value) && !string.IsNullOrEmpty(value))
                            {
                                ctx.ProtocolMessage.SetParameter(hint, value);
                            }
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async ctx =>
                    {
                        ctx.Principal = BuildSessionPrincipal(ctx, oidc.RolesClaim);
                        ctx.Properties!.IsPersistent = true;

                        // The provider owns the address, so a change made there is first seen here: a consent given for
                        // the old address is withdrawn, as for a change made in this product. Best effort: sending never
                        // depends on it, so a failure is logged and never fails the sign-in.
                        await ctx.HttpContext.RequestServices.GetRequiredService<SignOnEmailChangeDetector>().DetectBestEffortAsync(
                            ctx.Principal.FindFirst(JwtClaims.Sub)?.Value,
                            ctx.Principal.FindFirst(JwtClaims.Email)?.Value,
                            ctx.HttpContext.RequestAborted);

                        // This event runs once per browser sign-in (later requests carry the cookie), so it is where the
                        // product records its own last sign-in: the provider only knows about sign-ins to itself.
                        await ctx.HttpContext.RequestServices
                            .GetRequiredService<Application.Auth.Common.SignOnSignInRecorder>()
                            .RecordBestEffortAsync(ctx.Principal.FindFirst(JwtClaims.Sub)?.Value, ctx.HttpContext.RequestAborted);
                    },
                    OnRemoteFailure = ctx =>
                    {
                        // A callback with no matching attempt, a denied consent or a provider error: back to the app root,
                        // which asks to sign in again if it still needs a session.
                        ctx.Response.Redirect("/");
                        ctx.HandleResponse();
                        return Task.CompletedTask;
                    },
                };
            });

        // The browser-facing endpoints may live at another address than the one the API calls.
        services.PostConfigure<OpenIdConnectOptions>(ChallengeScheme, opts =>
        {
            if (publicAuthority != authority && opts.ConfigurationManager is { } inner)
            {
                opts.ConfigurationManager = new PublicEndpointConfigurationManager(inner, authority, publicAuthority);
            }
        });
        services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<OidcSessionTicketStore>((opts, store) => opts.SessionStore = store);

        // Roles live in this database; the transformation maps them onto the session principal.
        services.AddScoped<IClaimsTransformation, OidcSessionClaimsTransformation>();
    }

    /// <summary>Builds the principal the cookie session stores: standard claims only, typed as this scheme's identity.</summary>
    /// <param name="ctx">The validated token context.</param>
    /// <param name="rolesClaim">The configured provider roles claim name, if any.</param>
    /// <returns>The principal to sign in.</returns>
    private static ClaimsPrincipal BuildSessionPrincipal(TokenValidatedContext ctx, string? rolesClaim)
    {
        var source = ctx.Principal!;
        var claims = new List<Claim>();
        JsonWebToken? access = null;
        if (!string.IsNullOrEmpty(ctx.TokenEndpointResponse?.AccessToken))
        {
            try
            {
                access = new JsonWebTokenHandler().ReadJsonWebToken(ctx.TokenEndpointResponse.AccessToken);
            }
            catch (ArgumentException)
            {
                // An opaque access token carries no claims to read; the ID token is then the only source.
            }
        }

        foreach (var type in CopiedClaims)
        {
            // The ID token wins; the access token fills what it left out (some providers put sid or email only there).
            var value = source.FindFirst(type)?.Value;
            if (value is null && access is not null && access.TryGetPayloadValue<string>(type, out var fromAccess))
            {
                value = fromAccess;
            }

            if (!string.IsNullOrEmpty(value))
            {
                claims.Add(new Claim(type, value));
            }
        }

        if (!string.IsNullOrWhiteSpace(rolesClaim))
        {
            claims.AddRange(source.FindAll(rolesClaim).Select(c => new Claim(rolesClaim, c.Value)));
        }

        var identity = new ClaimsIdentity(claims, CookieScheme, JwtClaims.Name, ClaimTypes.Role);
        return new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Rebases the browser-facing endpoints of the discovery document onto the provider's public address, leaving
    /// the ones the API itself calls (token, keys) on the address it reached discovery at.
    /// </summary>
    private sealed class PublicEndpointConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        /// <summary>The manager that fetches the real document.</summary>
        private readonly IConfigurationManager<OpenIdConnectConfiguration> _inner;

        /// <summary>The address the API reaches the provider at.</summary>
        private readonly string _internal;

        /// <summary>The address browsers reach the provider at.</summary>
        private readonly string _public;

        /// <summary>Initializes a new instance of the <see cref="PublicEndpointConfigurationManager"/> class.</summary>
        /// <param name="inner">The manager that fetches the real document.</param>
        /// <param name="internalBase">The address the API reaches the provider at.</param>
        /// <param name="publicBase">The address browsers reach the provider at.</param>
        public PublicEndpointConfigurationManager(
            IConfigurationManager<OpenIdConnectConfiguration> inner, string internalBase, string publicBase)
        {
            _inner = inner;
            _internal = internalBase;
            _public = publicBase;
        }

        /// <inheritdoc/>
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
        {
            var configuration = await _inner.GetConfigurationAsync(cancel);
            configuration.AuthorizationEndpoint = Rebase(configuration.AuthorizationEndpoint);
            configuration.EndSessionEndpoint = Rebase(configuration.EndSessionEndpoint);
            return configuration;
        }

        /// <inheritdoc/>
        public void RequestRefresh()
        {
            _inner.RequestRefresh();
        }

        /// <summary>Moves an address from the internal base to the public one; other addresses are left alone.</summary>
        /// <param name="address">The endpoint address.</param>
        /// <returns>The rebased address.</returns>
        private string Rebase(string? address)
        {
            return address is not null && address.StartsWith(_internal, StringComparison.OrdinalIgnoreCase)
                ? _public + address[_internal.Length..]
                : address ?? string.Empty;
        }
    }
}
