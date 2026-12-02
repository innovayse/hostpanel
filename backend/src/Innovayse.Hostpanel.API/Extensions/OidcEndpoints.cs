using Innovayse.Hostpanel.API.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Innovayse.Hostpanel.API.Extensions;

/// <summary>
/// The routes of the generic OpenID Connect sign-in, on the same paths the browser sign-in has always used so the
/// addresses registered at the provider need no change: <c>GET /api/auth/login</c>, <c>POST /api/auth/logout</c> and
/// <c>POST /api/auth/backchannel-logout</c>. The callback route (<c>/api/auth/callback</c>) is answered by the OpenID Connect handler itself.
/// </summary>
public static class OidcEndpoints
{
    /// <summary>The back-channel logout receiver's route.</summary>
    public const string BackchannelLogoutPath = "/api/auth/backchannel-logout";

    /// <summary>The form field carrying the logout token.</summary>
    private const string LogoutTokenField = "logout_token";

    /// <summary>The <c>prompt</c> values a caller may ask for.</summary>
    private static readonly string[] Prompts = ["login", "select_account", "none", "consent"];

    /// <summary>Maps the three routes.</summary>
    /// <param name="app">The endpoint route builder.</param>
    /// <returns>The same builder.</returns>
    public static IEndpointRouteBuilder MapHostpanelOidcEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/login", Login).AllowAnonymous().WithTags("Auth");
        app.MapPost("/api/auth/logout", LogoutAsync).AllowAnonymous().WithTags("Auth");
        app.MapPost(BackchannelLogoutPath, BackchannelLogoutAsync).AllowAnonymous().WithTags("Auth");
        return app;
    }

    /// <summary>Starts the sign-in: redirects the browser to the provider, to return to <c>returnTo</c> afterwards.</summary>
    /// <param name="context">The request.</param>
    /// <returns>The challenge result.</returns>
    private static IResult Login(HttpContext context)
    {
        var properties = new AuthenticationProperties { RedirectUri = SafeLocalPath(context.Request.Query["returnTo"]) };
        var prompt = context.Request.Query["prompt"].ToString();
        if (Prompts.Contains(prompt, StringComparer.Ordinal))
        {
            properties.Items["prompt"] = prompt;
        }

        var hint = context.Request.Query["login_hint"].ToString().Trim();
        if (hint.Length is > 0 and <= 320)
        {
            properties.Items["login_hint"] = hint;
        }

        return Results.Challenge(properties, [OidcAuthenticationRegistration.ChallengeScheme]);
    }

    /// <summary>
    /// Ends this browser's session (the row is deleted, the cookie cleared) and answers where to send the browser
    /// to end the provider's session too.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="oidc">The OpenID Connect options, for the end-session endpoint and client id.</param>
    /// <returns>200 with <c>endSessionUrl</c> (null when the provider publishes no end-session endpoint); 400 for an unknown scope.</returns>
    private static async Task<IResult> LogoutAsync(HttpContext context, IOptionsMonitor<OpenIdConnectOptions> oidc)
    {
        var scope = context.Request.Query["scope"].ToString();
        if (scope.Length > 0
            && !string.Equals(scope, "this", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(scope, "allInBrowser", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Unrecognised logout scope.",
                detail: "Send scope=this (the default) or scope=allInBrowser.");
        }

        await context.SignOutAsync(OidcAuthenticationRegistration.CookieScheme);

        var options = oidc.Get(OidcAuthenticationRegistration.ChallengeScheme);
        string? endSessionUrl = null;
        try
        {
            var configuration = await options.ConfigurationManager!.GetConfigurationAsync(context.RequestAborted);
            if (!string.IsNullOrEmpty(configuration.EndSessionEndpoint))
            {
                var origin = $"{context.Request.Scheme}://{context.Request.Host}";
                endSessionUrl = $"{configuration.EndSessionEndpoint}"
                    + (configuration.EndSessionEndpoint.Contains('?') ? "&" : "?")
                    + $"client_id={Uri.EscapeDataString(options.ClientId ?? string.Empty)}"
                    + $"&post_logout_redirect_uri={Uri.EscapeDataString(origin)}";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The session here is already gone; failing to find the provider's logout page must not undo that.
            endSessionUrl = null;
        }

        return Results.Ok(new { endSessionUrl });
    }

    /// <summary>
    /// Receives an OpenID Connect Back-Channel Logout request from the provider and ends the sessions it names:
    /// one provider session when the token carries a <c>sid</c>, every session of the subject otherwise.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="validator">Validates the logout token.</param>
    /// <param name="db">The database holding the sessions.</param>
    /// <returns>200 once ended; 400 for a missing, malformed or invalid token.</returns>
    private static async Task<IResult> BackchannelLogoutAsync(
        HttpContext context,
        OidcLogoutTokenValidator validator,
        Innovayse.Hostpanel.Infrastructure.Persistence.AppDbContext db)
    {
        context.Response.Headers[HeaderNames.CacheControl] = "no-store";
        if (!context.Request.HasFormContentType)
        {
            return Results.BadRequest();
        }

        IFormCollection form;
        try
        {
            form = await context.Request.ReadFormAsync(context.RequestAborted);
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest();
        }

        var logout = await validator.ValidateAsync(form[LogoutTokenField].ToString(), context.RequestAborted);
        if (logout is not { } claims)
        {
            return Results.BadRequest();
        }

        var sessions = db.Set<Innovayse.Hostpanel.Infrastructure.Auth.OidcSession>();
        if (claims.SessionId is { } sid)
        {
            await sessions.Where(s => s.ProviderSessionId == sid).ExecuteDeleteAsync(context.RequestAborted);
        }
        else
        {
            await sessions.Where(s => s.Subject == claims.Subject).ExecuteDeleteAsync(context.RequestAborted);
        }

        return Results.Ok();
    }

    /// <summary>Accepts only an in-application path, so a sign-in cannot be used to bounce someone to another site.</summary>
    /// <param name="candidate">The requested return path.</param>
    /// <returns>The path, or <c>/</c> when it is not a plain local path.</returns>
    private static string SafeLocalPath(string? candidate)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return "/";
        }

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(candidate);
        }
        catch (UriFormatException)
        {
            return "/";
        }

        if (decoded.Any(char.IsControl) || !decoded.StartsWith('/') || (decoded.Length > 1 && decoded[1] is '/' or '\\'))
        {
            return "/";
        }

        return candidate;
    }
}
