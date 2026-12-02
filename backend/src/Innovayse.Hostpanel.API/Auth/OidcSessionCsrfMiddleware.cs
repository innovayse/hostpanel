using Innovayse.Hostpanel.Shared.Infrastructure;

namespace Innovayse.Hostpanel.API.Auth;

/// <summary>
/// Refuses a state-changing request that carries the OIDC session cookie but not the
/// <c>X-Requested-With: XMLHttpRequest</c> header a cross-site page cannot attach. Bearer callers and
/// requests without the cookie (the back-channel logout receiver, webhooks) pass untouched.
/// </summary>
public sealed class OidcSessionCsrfMiddleware
{
    /// <summary>The next middleware.</summary>
    private readonly RequestDelegate _next;

    /// <summary>The session cookie's name.</summary>
    private readonly string _cookieName;

    /// <summary>Initializes a new instance of the <see cref="OidcSessionCsrfMiddleware"/> class.</summary>
    /// <param name="next">The next middleware.</param>
    /// <param name="cookieName">The session cookie's name.</param>
    public OidcSessionCsrfMiddleware(RequestDelegate next, string cookieName)
    {
        _next = next;
        _cookieName = cookieName;
    }

    /// <summary>Runs the check.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task that completes when the request has been handled.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (CsrfRule.ChangesState(request)
            && request.Cookies.ContainsKey(_cookieName)
            && !CsrfRule.HasBearer(request)
            && !CsrfRule.HasRequestedWith(request))
        {
            await ErrorBody.WriteAsync(context, CsrfRule.Refusal(context.RequestServices), context.RequestAborted);
            return;
        }

        await _next(context);
    }
}
