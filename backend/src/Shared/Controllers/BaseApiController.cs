using System.Text.Json;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Contracts.Interfaces;
using Innovayse.Hostpanel.Shared.Filters;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.Models.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Shared.Controllers;

/// <summary>
/// The base of every controller: the members that turn a <see cref="Result"/> into HTTP. A
/// controller binds, dispatches once and hands the outcome here; it never names a status code
/// and never builds a body. Authorization is required by default so that a controller added
/// without an attribute is closed rather than open. The one status declared here is the one every
/// action can answer: 500 from the exception middleware. Every other status is declared where it is
/// true: 400 and 422 on the actions that bind input or map a refusal to them, 401 on the actions
/// behind authentication, and 429 on each controller the rate limiter measures (every one except the
/// exempt liveness probe).
/// </summary>
[Authorize]
[ApiController]
[ServiceFilter(typeof(ActionTimingFilter))]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
public abstract class BaseApiController : ControllerBase
{
    /// <summary>
    /// Gets the address the request came from, as the connection reports it; <see langword="null"/> when it reports none.
    /// For the evidence of a consent that an action overlays on its command, so a client cannot write its own.
    /// </summary>
    protected string? RequestIpAddress => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Gets the browser identification the request carries; <see langword="null"/> when the header is absent or empty.
    /// For the evidence of a consent that an action overlays on its command, so a client cannot write its own.
    /// </summary>
    protected string? RequestUserAgent
    {
        get
        {
            var userAgent = Request.Headers.UserAgent.ToString();
            return userAgent.Length > 0 ? userAgent : null;
        }
    }

    /// <summary>Answers a refusal in the product's shape.</summary>
    /// <param name="type">The error code.</param>
    /// <param name="title">The class of failure.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="detail">The localized sentence.</param>
    /// <param name="errors">Field-level messages, if any.</param>
    /// <returns>The response.</returns>
    protected IActionResult Error(
        string type, string title, int status, string detail, Dictionary<string, List<string>>? errors = null)
    {
        return ErrorBody.ToActionResult(new ErrorResponse(type, title, status, detail, errors));
    }

    /// <summary>200 with the value, or the mapped refusal.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleResult<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsFailure ? MapFailure(result) : Ok(result.Value);
    }

    /// <summary>A short plain-text answer that no cache may keep, or the mapped refusal.</summary>
    /// <remarks>
    /// For a proof a caller fetches once (the registry challenge): <c>text/plain; charset=utf-8</c> and <c>Cache-Control: no-store</c>,
    /// so a proxy never keeps a value that was true only while it was served. The text is written exactly as the handler gave it.
    /// </remarks>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandlePlainText(Result<string> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            return MapFailure(result);
        }

        Response.Headers.CacheControl = "no-store";
        return Content(result.Value!, "text/plain", System.Text.Encoding.UTF8);
    }

    /// <summary>200 with a one-time secret that no cache may keep, or the mapped refusal.</summary>
    /// <remarks>
    /// For an answer that is a credential the caller sees once (a root password, a console address): <c>Cache-Control: no-store</c>
    /// on the success, so neither the browser nor a proxy in between keeps a copy for the next person at the same machine.
    /// </remarks>
    /// <typeparam name="T">The secret's DTO type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleSecret<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            return MapFailure(result);
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(result.Value);
    }

    /// <summary>204, or the mapped refusal.</summary>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleResult(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsFailure ? MapFailure(result) : NoContent();
    }

    /// <summary>200 with an empty body, or the mapped refusal.</summary>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleResultOk(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsFailure ? MapFailure(result) : Ok();
    }

    /// <summary>200 with data that did not come from a use case (a health probe, a static list).</summary>
    /// <typeparam name="T">The data type.</typeparam>
    /// <param name="data">The payload written as the response body.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleData<T>(T data)
    {
        return Ok(data);
    }

    /// <summary>201 with a relative location.</summary>
    /// <typeparam name="T">The created resource type.</typeparam>
    /// <param name="relativeUri">Where the resource now lives, relative to the API root.</param>
    /// <param name="value">The resource.</param>
    /// <returns>The response.</returns>
    protected IActionResult CreatedResult<T>(string relativeUri, T value)
    {
        return Created(relativeUri, value);
    }

    /// <summary>
    /// A sign-in answer: sets the httpOnly session cookie when the outcome carries a session token,
    /// and answers 200 with the outcome itself as the body, or answers the mapped refusal.
    /// </summary>
    /// <remarks>
    /// The token stays in the body as well as in the cookie, because the sign-in endpoints have a
    /// second class of caller, anything scripted or machine-to-machine, which has no cookie jar.
    /// An outcome with no session token (a second factor is still owed) sets no cookie.
    /// </remarks>
    /// <typeparam name="T">The sign-in outcome type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleSession<T>(Result<T> result)
        where T : ISessionGrant
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure || result.Value is null)
        {
            return MapFailure(result);
        }

        if (result.Value.SessionToken is { } token)
        {
            LocalSessionCookie.Issue(HttpContext, token);
        }

        return Ok(result.Value);
    }

    /// <summary>Clears the httpOnly session cookie and answers 200 with the value, or answers the mapped refusal.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleSessionEnded<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            return MapFailure(result);
        }

        LocalSessionCookie.Clear(HttpContext);
        return Ok(result.Value);
    }

    /// <summary>A success that is not a plain 200; the refusal path stays identical.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <param name="onSuccess">What to answer with on success.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleResult<T>(Result<T> result, Func<T, IActionResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);

        return result.IsSuccess ? onSuccess(result.Value!) : MapFailure(result);
    }

    /// <summary>The file download the handler produced, or the mapped refusal.</summary>
    /// <remarks>
    /// Every download is marked <c>private, no-store</c>. What goes out this way is an invoice or
    /// a report about somebody's account, so neither the browser nor a proxy in between should keep
    /// a copy for the next person at the same machine or behind the same cache.
    /// </remarks>
    /// <typeparam name="T">The export DTO type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>A file response with the DTO's bytes, content type and download name.</returns>
    protected IActionResult FileResult<T>(Result<T> result)
        where T : IFileDownload
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure || result.Value is null)
        {
            return MapFailure(result);
        }

        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value.FileContent, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>An image the host serves inline from memory (a plugin icon), with the headers that keep it inert.</summary>
    /// <remarks>
    /// The body is untrusted markup when it is an SVG: <c>X-Content-Type-Options: nosniff</c> pins the declared type and
    /// the policy <c>default-src 'none'; style-src 'unsafe-inline'</c> stops script, frames and every fetch if the file is
    /// opened on its own. The strong entity tag lets the browser revalidate and be answered 304 (<c>File</c> compares it
    /// with <c>If-None-Match</c>), so a plugin upgrade shows its new icon after at most the max-age window.
    /// </remarks>
    /// <param name="content">The checked image bytes.</param>
    /// <param name="contentType">The media type of the bytes.</param>
    /// <param name="eTag">The strong entity tag of the bytes, quoted.</param>
    /// <returns>The image response, or 304 when the caller already holds it.</returns>
    protected IActionResult InlineImage(byte[] content, string contentType, string eTag)
    {
        ArgumentNullException.ThrowIfNull(content);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'";
        Response.Headers.CacheControl = "private, max-age=300, must-revalidate";
        return File(content, contentType, null, new Microsoft.Net.Http.Headers.EntityTagHeaderValue(eTag));
    }

    /// <summary>An image whose every load must reach the server (a tracking pixel), or the mapped refusal.</summary>
    /// <remarks>
    /// <c>Cache-Control: no-store</c>, so neither the browser nor a proxy answers a later load from its copy and the load that
    /// the use case counts is never swallowed.
    /// </remarks>
    /// <param name="result">The handler's outcome.</param>
    /// <param name="content">The image bytes.</param>
    /// <param name="contentType">The media type of the bytes.</param>
    /// <returns>The image response.</returns>
    protected IActionResult HandleUncachedImage(Result result, byte[] content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(content);

        if (result.IsFailure)
        {
            return MapFailure(result);
        }

        Response.Headers.CacheControl = "no-store";
        return File(content, contentType);
    }

    /// <summary>302 to the address the handler produced, or the mapped refusal.</summary>
    /// <remarks>
    /// <c>Cache-Control: no-store</c>, so a click is counted every time. The address must come from stored data, never from the
    /// request, or the action becomes an open redirect; the handler owns that guarantee, this method only sends the reader on.
    /// </remarks>
    /// <param name="result">The handler's outcome, holding the absolute address.</param>
    /// <returns>The redirect response.</returns>
    protected IActionResult HandleRedirect(Result<string> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            return MapFailure(result);
        }

        Response.Headers.CacheControl = "no-store";
        return Redirect(result.Value!);
    }

    /// <summary>202 with no body for queued work, or the mapped refusal.</summary>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult AcceptedResult(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsFailure ? MapFailure(result) : StatusCode(StatusCodes.Status202Accepted);
    }

    /// <summary>
    /// The reply a use case forwarded from a plugin, or the mapped refusal: a success answers with the status the
    /// plugin chose and its JSON body (or none), a redirect answers with its status, its checked address and no body, and a
    /// problem answers in the standard error body with that status.
    /// </summary>
    /// <remarks>
    /// The one place a status that is not ours to choose reaches the wire, so no controller names one. A problem
    /// carries its finished sentence already, in the caller's language, and a 503 problem also carries
    /// <c>Retry-After</c> like every other 503.
    /// </remarks>
    /// <typeparam name="T">The forwarded reply type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleForwarded<T>(Result<T> result)
        where T : IForwardedReply
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure || result.Value is null)
        {
            return MapFailure(result);
        }

        var reply = result.Value;
        if (reply.ErrorCode is not null)
        {
            RetryAfterHeader.ApplyFor(HttpContext, reply.Status);
            return Error(reply.ErrorCode, ReasonPhrases.GetReasonPhrase(reply.Status), reply.Status, reply.Detail ?? string.Empty);
        }

        if (reply.Stream is { } stream)
        {
            return HandleStream(Result<StreamedReply>.Success(stream));
        }

        // A redirect carries its address and nothing else; the use case has already checked the address against the host's rules.
        if (reply.Location is { } location)
        {
            return new RedirectReplyResult(reply.Status, location);
        }

        // A raw reply is written as the sender chose: its bytes, media type and status, with no serialisation. An HTML page also
        // carries the origins it may reach, which the use case worked out from the plugin's manifest.
        if (reply.RawBody is { } raw && reply.ContentType is { } contentType)
        {
            return new RawReplyResult(reply.Status, raw, contentType, reply.PageOrigins);
        }

        // A JsonResult, not an ObjectResult: content negotiation would write a plugin's bare string as text/plain, and a
        // plugin that returned a JSON document must get a JSON document whatever the caller's Accept header says.
        return reply.Body is null ? StatusCode(reply.Status) : new JsonResult(reply.Body) { StatusCode = reply.Status };
    }

    /// <summary>
    /// A stream of server-sent events, or the mapped refusal. The refusal is answered before the first event, with its own
    /// status and the standard error body; once the stream has started the status is 200 and cannot change.
    /// </summary>
    /// <remarks>
    /// The response is <c>text/event-stream</c>, <c>Cache-Control: no-cache</c> and <c>X-Accel-Buffering: no</c>, each event
    /// is flushed as it is produced, a comment line is sent after every silence of the reply's heartbeat, and the events are
    /// enumerated with the request abort token so a disconnect cancels the producer. The response filters and the resource
    /// filters that registered something for disposal (a concurrency lease) release it when the stream has ended.
    /// </remarks>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleStream(Result<StreamedReply> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure || result.Value is null)
        {
            return MapFailure(result);
        }

        var services = HttpContext.RequestServices;
        return new EventStreamResult(
            result.Value,
            services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<ILogger<EventStreamResult>>());
    }

    /// <summary>
    /// The outcome of a use case that may have streamed its progress while it ran. When it opened a stream (the caller asked
    /// for <c>text/event-stream</c> and the use case reported a step), the stream ends with a <c>done</c> event carrying the
    /// value, or a <c>failed</c> event carrying the standard error body; otherwise the answer is <see cref="HandleResult{T}(Result{T})"/>,
    /// so a refusal before the first event keeps its own status and the standard error body.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult HandleReported<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!EventStreamWriter.IsOpen(Response))
        {
            return HandleResult(result);
        }

        if (result.IsFailure)
        {
            return FailedEvent(result);
        }

        var json = HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        return new EventStreamEndResult(new StreamedEvent(JsonSerializer.Serialize(result.Value, json), EventStreamEndResult.DoneEvent));
    }

    /// <summary>
    /// The outcome of queued work with no value (a restart) that may have streamed its progress while it ran: a <c>done</c>
    /// event with an empty object, or a <c>failed</c> event, once a stream is open; otherwise <see cref="AcceptedResult"/>.
    /// </summary>
    /// <param name="result">The handler's outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult AcceptedOrReported(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!EventStreamWriter.IsOpen(Response))
        {
            return AcceptedResult(result);
        }

        return result.IsFailure ? FailedEvent(result) : new EventStreamEndResult(new StreamedEvent("{}", EventStreamEndResult.DoneEvent));
    }

    /// <summary>The <c>failed</c> event of an open stream: the body <see cref="MapFailure"/> would have answered with, as its data.</summary>
    /// <param name="result">A failed outcome.</param>
    /// <returns>The result that ends the stream.</returns>
    private EventStreamEndResult FailedEvent(Result result)
    {
        var body = ErrorBody.ForCode(HttpContext.RequestServices, result.ErrorCode ?? SharedErrorCodes.Unexpected);
        return new EventStreamEndResult(new StreamedEvent(ErrorBody.Serialize(body), EventStreamEndResult.FailedEvent));
    }

    /// <summary>Maps a refusal to its status and localizes its sentence by code; a 503 also carries <c>Retry-After</c>.</summary>
    /// <remarks>
    /// Protected so that an action needing a non-default success shape routes its failure through
    /// the one canonical mapping instead of choosing a status itself.
    /// </remarks>
    /// <param name="result">A failed outcome.</param>
    /// <returns>The response.</returns>
    protected IActionResult MapFailure(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var code = result.ErrorCode ?? SharedErrorCodes.Unexpected;
        var (status, title) = StatusMapping.For(code);

        // Localized by code, not by the handler's English sentence: the resource file holds the
        // person-facing wording in every language, and the handler's Error string goes to the log.
        var resolver = HttpContext.RequestServices.GetRequiredService<IErrorMessageResolver>();
        RetryAfterHeader.ApplyFor(HttpContext, status);
        return Error(code, title, status, resolver.Resolve(code), result.Errors);
    }
}
