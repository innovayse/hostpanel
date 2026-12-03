using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using AspNetForwardedHeadersOptions = Microsoft.AspNetCore.Builder.ForwardedHeadersOptions;

namespace Innovayse.Hostpanel.Shared.Extensions;

/// <summary>
/// Registers this API's rate limiting: one global budget every request is measured against, four
/// named tiers an action may opt into on top of it, and the forwarded-header handling both depend
/// on.
/// </summary>
/// <remarks>
/// <para>
/// <b>Global first, policies second.</b> The decisive choice here is that
/// <see cref="RateLimiterOptions.GlobalLimiter"/> is set, so nothing is unlimited by default. An
/// opt-in scheme protects only what somebody remembered to decorate, and this API has
/// fifty-eight controllers: "remembered to decorate" is not a property that survives the next
/// controller anyone adds. The named policies tighten specific areas; they never turn limiting on.
/// </para>
/// <para>
/// <b>Both limiters apply, and the stricter one binds.</b> A request to an endpoint carrying a
/// policy spends from that policy's budget <i>and</i> from the global one. That is harmless while
/// every named tier is smaller than <see cref="RateLimitOptions.Global"/>, and silently wrong the
/// moment one is not: a tier meant to be more generous than the backstop would be capped by it,
/// with nothing to say so. Rather than exempt decorated endpoints from the global limiter, which
/// would take the backstop away from precisely the routes that matter most, the invariant is
/// checked at startup, so a tier raised above the global refuses to boot instead of quietly
/// having no effect.
/// </para>
/// <para>
/// <b>Partitioned by subject, then by address.</b> A signed-in caller is measured on their own
/// account. Only a caller with no credential falls back to an address, and that matters here
/// because a whole office behind one NAT, and every browser behind one corporate proxy, share an
/// address: limiting on it alone lets one person's burst refuse their colleagues.
/// </para>
/// </remarks>
public static class RateLimitingExtensions
{
    /// <summary>Key under which each partitioner records which policy it applied.</summary>
    /// <remarks>
    /// The rejection callback is handed a lease and an <c>HttpContext</c> and nothing that says
    /// which limiter refused, so the partitioner, the one place that knows, writes it down.
    /// Without it the log line and the <c>X-RateLimit-Policy</c> header cannot name the budget
    /// that was spent, and a limit nobody can attribute is a limit nobody can tune.
    /// </remarks>
    private const string PolicyItemKey = "Hostpanel.RateLimit.Policy";

    /// <summary>The name recorded for the global budget, which is not an opt-in policy.</summary>
    private const string GlobalPolicyName = "global";

    /// <summary>Logger category for the rejection warnings.</summary>
    private const string LoggerCategory = "Innovayse.Hostpanel.API.RateLimiting";

    /// <summary>
    /// Binds the <c>RateLimit</c> section and registers forwarded-header handling, the global
    /// limiter and the named policies.
    /// </summary>
    /// <param name="services">The service collection to register into. The section is bound from the
    /// host's own configuration service, so nothing here takes an <c>IConfiguration</c> or reads a
    /// settings key.</param>
    /// <param name="environment">The host environment, used to switch limiting off under
    /// <c>Testing</c>.</param>
    /// <returns>The same collection, so calls can be chained.</returns>
    public static IServiceCollection AddPlatformRateLimiting(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        // The startup validation is what turns a typo in appsettings into a refused boot instead
        // of a budget silently at zero. The limiter and the forwarded-header options below read
        // the validated values through IOptions<T>, so they never see an unvalidated number.
        services.AddOptions<RateLimitOptions>()
            .BindConfiguration(RateLimitOptions.SectionName)
            .Validate(
                o => IsPositive(o.Global) && IsPositive(o.Auth) && IsPositive(o.Upstream)
                    && IsPositive(o.Strict) && IsPositive(o.SshKeys) && IsPositive(o.VirtualServer) && IsPositive(o.LicenceRebind) && IsPositive(o.ServiceWipe) && IsPositive(o.HostingResources)
                    && IsPositive(o.PluginOrderRead)
                    && IsPositive(o.PluginDefault)
                    && IsPositive(o.PluginStrict) && IsPositive(o.PluginHeavy) && IsPositive(o.PluginCallback)
                    && o.ConcurrentPermitLimit > 0 && o.PluginStreamPermitLimit > 0 && o.TrustedProxyCount >= 0,
                $"Every {RateLimitOptions.SectionName} tier needs a positive PermitLimit and "
                    + "WindowSeconds, ConcurrentPermitLimit and PluginStreamPermitLimit must be positive, "
                    + "and TrustedProxyCount must not be negative.")

            // The invariant the class documents. A tier raised above the global backstop would be
            // capped by it and appear to have been applied, which is the failure mode worth
            // refusing to start over rather than discovering from a support ticket.
            .Validate(
                o => o.Auth.PermitLimit <= o.Global.PermitLimit
                    && o.Upstream.PermitLimit <= o.Global.PermitLimit
                    && o.Strict.PermitLimit <= o.Global.PermitLimit
                    && o.SshKeys.PermitLimit <= o.Global.PermitLimit
                    && o.VirtualServer.PermitLimit <= o.Global.PermitLimit
                    && o.LicenceRebind.PermitLimit <= o.Global.PermitLimit
                    && o.ServiceWipe.PermitLimit <= o.Global.PermitLimit
                    && o.HostingResources.PermitLimit <= o.Global.PermitLimit
                    && o.PluginOrderRead.PermitLimit <= o.Global.PermitLimit
                    && o.PluginDefault.PermitLimit <= o.Global.PermitLimit
                    && o.PluginStrict.PermitLimit <= o.Global.PermitLimit
                    && o.PluginHeavy.PermitLimit <= o.Global.PermitLimit
                    && o.PluginCallback.PermitLimit <= o.Global.PermitLimit,
                $"No {RateLimitOptions.SectionName} tier may allow more than Global, because the "
                    + "global budget applies to every request as well: the smaller of the two "
                    + "always binds, so a larger tier would silently have no effect.")

            // The plugin tiers are a ladder: a heavy route is never allowed more than a strict one,
            // nor a strict one more than the default. A swapped pair would let the route a manifest
            // marks as costly out-run the ordinary ones, so the boot is refused instead.
            .Validate(
                o => o.PluginHeavy.PermitLimit <= o.PluginStrict.PermitLimit
                    && o.PluginStrict.PermitLimit <= o.PluginDefault.PermitLimit,
                $"The {RateLimitOptions.SectionName} plugin tiers must be ordered: PluginHeavy may not "
                    + "allow more than PluginStrict, and PluginStrict may not allow more than PluginDefault.")

            // A proxy entry that does not parse would otherwise be dropped in silence, and the
            // proxy it meant would stop being believed with nothing to say why.
            .Validate(
                o => o.KnownProxies.All(p => IPAddress.TryParse(p, out _))
                    && o.KnownNetworks.All(n => System.Net.IPNetwork.TryParse(n, out _)),
                $"Every {RateLimitOptions.SectionName} KnownProxies entry must be an IP address and every "
                    + "KnownNetworks entry a CIDR range.")
            .ValidateOnStart();

        // Forwarded-header handling is configured here, beside the proxy settings it shares, rather
        // than as a second setting somewhere else that could disagree with it. Only the configured
        // proxies are believed: the framework's loopback default is replaced, never widened to "any".
        // The local session cookie does not rely on the forwarded scheme: it is Secure outside Development.
        services.AddOptions<AspNetForwardedHeadersOptions>()
            .Configure<IOptions<RateLimitOptions>>((options, limits) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = limits.Value.TrustedProxyCount;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var proxy in limits.Value.KnownProxies)
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in limits.Value.KnownNetworks)
            {
                var range = System.Net.IPNetwork.Parse(network);
                options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(range.BaseAddress, range.PrefixLength));
            }
        });

        // Integration tests drive the same host and would otherwise spend a shared budget across a
        // whole run: a suite that passes alone and fails when another one runs beside it, which
        // is the worst shape a test failure can take. The suites name this environment explicitly
        // (a WebApplicationFactory calling UseEnvironment("Testing")), the same switch Program.cs
        // already uses for Serilog, migrations and seeding.
        //
        // NoLimiter rather than a limit of int.MaxValue: there is no counter to keep and no
        // partition dictionary to grow, so the behaviour is "off" rather than "improbably large".
        var limitingDisabled = environment.IsEnvironment(EnvironmentNames.Testing);

        // The plugin routes' budgets cannot be named policies: the tier is the one the matched route declares in its
        // manifest, and the key is the plugin plus the client account, neither of which is known until the route has
        // been matched. The plugin call filter acquires from this instead, with the same switch for Testing.
        services.AddSingleton(provider =>
            new PluginRateLimiter(provider.GetRequiredService<IOptions<RateLimitOptions>>().Value, limitingDisabled));

        services.AddRateLimiter(options =>
        {
            // 429, not the framework's default 503. The two mean opposite things to a caller: 503
            // says the server is unavailable and invites the retry that transport-level clients
            // perform automatically, while 429 says the caller is going too fast and is the only
            // one of the two a client can act on correctly.
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = OnRejectedAsync;
        });

        // The budgets come from the validated RateLimit section, read once when the limiter
        // options are first built at startup.
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitOptions>>((options, limitsOptions) =>
        {
            var limits = limitsOptions.Value;

            // An action exempt from limiting says so itself with [DisableRateLimiting], which the
            // middleware honours before any limiter, the global one included, is consulted. That
            // attribute is the one place an exemption is declared; nothing here lists paths.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (limitingDisabled)
                {
                    return RateLimitPartition.GetNoLimiter(GlobalPolicyName);
                }

                return SlidingWindowPartition(context, GlobalPolicyName, limits.Global);
            });

            options.AddPolicy(
                RateLimitPolicies.Auth,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.Auth)
                    : SlidingWindowPartition(context, RateLimitPolicies.Auth, limits.Auth));

            options.AddPolicy(
                RateLimitPolicies.Upstream,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.Upstream)
                    : SlidingWindowPartition(context, RateLimitPolicies.Upstream, limits.Upstream));

            options.AddPolicy(
                RateLimitPolicies.Strict,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.Strict)
                    : SlidingWindowPartition(context, RateLimitPolicies.Strict, limits.Strict));

            options.AddPolicy(
                RateLimitPolicies.SshKeys,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.SshKeys)
                    : SlidingWindowPartition(context, RateLimitPolicies.SshKeys, limits.SshKeys));

            options.AddPolicy(
                RateLimitPolicies.VirtualServer,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.VirtualServer)
                    : SlidingWindowPartition(context, RateLimitPolicies.VirtualServer, limits.VirtualServer));

            options.AddPolicy(
                RateLimitPolicies.LicenceRebind,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.LicenceRebind)
                    : SlidingWindowPartition(context, RateLimitPolicies.LicenceRebind, limits.LicenceRebind));

            options.AddPolicy(
                RateLimitPolicies.ServiceWipe,
                context => limitingDisabled
                    ? RateLimitPartition.GetNoLimiter(RateLimitPolicies.ServiceWipe)
                    : SlidingWindowPartition(context, RateLimitPolicies.ServiceWipe, limits.ServiceWipe));

            options.AddPolicy(
                RateLimitPolicies.Concurrent,
                context =>
                {
                    if (limitingDisabled)
                    {
                        return RateLimitPartition.GetNoLimiter(RateLimitPolicies.Concurrent);
                    }

                    context.Items[PolicyItemKey] = RateLimitPolicies.Concurrent;

                    return RateLimitPartition.GetConcurrencyLimiter(
                        $"{RateLimitPolicies.Concurrent}|{ResolvePartitionKey(context)}",
                        _ => RateLimiterBudgets.Concurrency(limits.ConcurrentPermitLimit));
                });
        });

        return services;
    }

    /// <summary>The budget a policy allows, for the <c>X-RateLimit-Limit</c> header.</summary>
    /// <param name="policy">The policy that refused the request.</param>
    /// <param name="limits">The validated limits.</param>
    /// <returns>The policy's permit limit, or null for a name this API does not register.</returns>
    private static int? PermitLimitFor(string policy, RateLimitOptions limits) => policy switch
    {
        GlobalPolicyName => limits.Global.PermitLimit,
        RateLimitPolicies.Auth => limits.Auth.PermitLimit,
        RateLimitPolicies.Upstream => limits.Upstream.PermitLimit,
        RateLimitPolicies.Strict => limits.Strict.PermitLimit,
        RateLimitPolicies.SshKeys => limits.SshKeys.PermitLimit,
        RateLimitPolicies.VirtualServer => limits.VirtualServer.PermitLimit,
        RateLimitPolicies.LicenceRebind => limits.LicenceRebind.PermitLimit,
        RateLimitPolicies.ServiceWipe => limits.ServiceWipe.PermitLimit,
        RateLimitPolicies.Concurrent => limits.ConcurrentPermitLimit,
        RateLimitPolicies.PluginDefault => limits.PluginDefault.PermitLimit,
        RateLimitPolicies.PluginStrict => limits.PluginStrict.PermitLimit,
        RateLimitPolicies.PluginHeavy => limits.PluginHeavy.PermitLimit,
        RateLimitPolicies.PluginStream => limits.PluginStreamPermitLimit,
        RateLimitPolicies.PluginCallback => limits.PluginCallback.PermitLimit,
        _ => null,
    };

    /// <summary>Reports whether a tier carries usable numbers.</summary>
    /// <param name="tier">The tier to check.</param>
    /// <returns><see langword="true"/> when both of its values are positive.</returns>
    private static bool IsPositive(RateLimitTierOptions tier) =>
        tier.PermitLimit > 0 && tier.WindowSeconds > 0;

    /// <summary>
    /// Builds the sliding-window partition for one request under one tier, and records which
    /// policy it belongs to.
    /// </summary>
    /// <param name="context">The request being partitioned.</param>
    /// <param name="policyName">The policy this partition belongs to, used in the rejection
    /// headers and log line.</param>
    /// <param name="tier">The budget to apply.</param>
    /// <returns>The partition this request is counted in.</returns>
    private static RateLimitPartition<string> SlidingWindowPartition(
        HttpContext context, string policyName, RateLimitTierOptions tier)
    {
        context.Items[PolicyItemKey] = policyName;

        // The policy name is part of the key so that the global budget and a tighter tier applied
        // to the same request are readable apart in a dump. They are separate limiter instances,
        // so this is legibility rather than correctness.
        var key = $"{policyName}|{ResolvePartitionKey(context)}";

        return RateLimitPartition.GetSlidingWindowLimiter(key, _ => RateLimiterBudgets.SlidingWindow(tier));
    }

    /// <summary>
    /// Works out which bucket a request is counted in: the signed-in subject where there is one,
    /// otherwise the client address.
    /// </summary>
    /// <param name="context">The request being partitioned.</param>
    /// <returns>A partition key, prefixed <c>user:</c> or <c>ip:</c> so the two can never
    /// collide.</returns>
    /// <remarks>
    /// <para>
    /// Three claim types are tried because this API accepts three credentials. The sign-on provider's bearer
    /// tokens are read with inbound claim mapping switched off, so the subject arrives as the raw
    /// <c>sub</c> claim rather than as <c>NameIdentifier</c>; locally issued tokens and the cookie
    /// session put it in one or the other depending on how the principal was built. Missing all
    /// three is treated as anonymous rather than as an error: a caller whose identity cannot be
    /// read is exactly the caller who should be limited by address.
    /// </para>
    /// <para>
    /// This only works because <c>UseRateLimiter</c> runs <i>after</i> authentication. Moved above
    /// it, <c>context.User</c> is empty on every request, the <c>user:</c> branch becomes
    /// unreachable, and the limiter silently degrades to one bucket per address, which for the
    /// client portal, whose Nuxt server calls this API from a single container, is one bucket for
    /// the entire customer base. Nothing fails; it simply stops protecting anyone.
    /// </para>
    /// </remarks>
    private static string ResolvePartitionKey(HttpContext context)
    {
        var subject = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? context.User.FindFirst(JwtClaims.Sub)?.Value
            ?? context.User.Identity?.Name;

        return string.IsNullOrWhiteSpace(subject)
            ? $"ip:{ResolveClientAddress(context)}"
            : $"user:{subject}";
    }

    /// <summary>
    /// The address of whoever actually sent the request, as resolved through the proxy chain.
    /// </summary>
    /// <param name="context">The request to resolve for.</param>
    /// <returns>The client address, falling back to loopback when the connection carries
    /// none.</returns>
    /// <remarks>
    /// <para>
    /// <b>Read nothing else, and do not "improve" this.</b> The obvious implementation, read
    /// <c>CF-Connecting-IP</c>, then the first entry of <c>X-Forwarded-For</c>, then
    /// <c>X-Real-IP</c>, is a bypass, not a belt-and-braces. Every one of those is a header the
    /// caller writes. Proxies <i>append</i> to <c>X-Forwarded-For</c>, so whatever a client puts
    /// there stays at the left-hand end: reading the first entry lets any caller mint a fresh
    /// partition key on every request and never reach a limit at all, while the code reads as
    /// though it works. <c>CF-Connecting-IP</c> is worse: no deployment of this product sits
    /// behind a CDN / reverse proxy, so nothing in the chain strips a forged one.
    /// </para>
    /// <para>
    /// <c>Connection.RemoteIpAddress</c> is the correct source because <c>UseForwardedHeaders</c>
    /// has already run and resolved it from the <i>right-hand</i> end of the header, consuming
    /// exactly <see cref="RateLimitOptions.TrustedProxyCount"/> entries: the ones the trusted
    /// proxies appended, which a client cannot write. A forged entry is simply left behind.
    /// </para>
    /// <para>
    /// Loopback rather than a shared "unknown" bucket when there is no connection address at all:
    /// a single named bucket for every unidentifiable caller is one an attacker can deliberately
    /// join in order to spend somebody else's budget.
    /// </para>
    /// </remarks>
    private static string ResolveClientAddress(HttpContext context) =>
        (context.Connection.RemoteIpAddress ?? IPAddress.Loopback).ToString();

    /// <summary>
    /// Answers a refused request: the RFC 6585 headers, a warning naming what was spent, and the
    /// platform's own error body.
    /// </summary>
    /// <param name="context">The rejection, carrying the lease that was refused.</param>
    /// <param name="cancellationToken">Cancellation token for writing the body.</param>
    /// <returns>A task that completes once the response has been written.</returns>
    /// <remarks>
    /// <para>
    /// <b>The body is the one error body every surface writes</b> (<c>ErrorBody</c>): the code
    /// <see cref="SharedErrorCodes.RateLimited"/>, its status from <c>StatusMapping</c> and its
    /// sentence from the error messages in the request's language. Everything a caller might want to
    /// know about the limit travels in the headers, where it is standard, rather than in extra body
    /// fields that would make 429 the one failure on this API with a shape of its own.
    /// </para>
    /// <para>
    /// Without a body at all the response is empty, and the client BFF's error reader falls back
    /// to its generic sentence, so the visitor is told "something went wrong" and retries
    /// straight into the same wall, which is the one behaviour the limit exists to prevent.
    /// </para>
    /// </remarks>
    private static async ValueTask OnRejectedAsync(
        OnRejectedContext context,
        CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;

        var policy = httpContext.Items.TryGetValue(PolicyItemKey, out var recorded)
            && recorded is string recordedName
                ? recordedName
                : GlobalPolicyName;

        await WriteRejectionAsync(httpContext, policy, context.Lease, ResolvePartitionKey(httpContext), cancellationToken);
    }

    /// <summary>
    /// Writes the refusal of a request: the RFC 6585 headers, a warning naming what was spent, and the platform's own
    /// error body. The one writer of a 429, shared by the middleware's rejection callback and by a limiter that is
    /// asked from inside the pipeline (the plugin call filter), so the two can never answer differently.
    /// </summary>
    /// <param name="httpContext">The request being refused.</param>
    /// <param name="policy">The policy that refused it, named in <c>X-RateLimit-Policy</c> and in the log line.</param>
    /// <param name="lease">The lease that was refused, which carries the retry hint when the limiter has one.</param>
    /// <param name="partitionKey">The bucket that was spent, written to the log line.</param>
    /// <param name="cancellationToken">Cancellation token for writing the body.</param>
    /// <returns>A task that completes once the response has been written.</returns>
    public static async ValueTask WriteRejectionAsync(
        HttpContext httpContext,
        string policy,
        RateLimitLease lease,
        string partitionKey,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(lease);

        // The window limiters report how long is left; the concurrency limiter has nothing to
        // report, because what frees a permit is another request finishing rather than a clock.
        // One second is the honest answer there, come back shortly, rather than a made-up
        // window that would have the caller wait longer than necessary.
        var retryAfterSeconds = lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 1;

        var headers = httpContext.Response.Headers;
        headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        headers["X-RateLimit-Policy"] = policy;
        headers["X-RateLimit-Remaining"] = "0";
        headers["X-RateLimit-Reset"] = httpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow()
            .AddSeconds(retryAfterSeconds)
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);

        var limits = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        if (PermitLimitFor(policy, limits) is { } permitLimit)
        {
            headers["X-RateLimit-Limit"] = permitLimit.ToString(CultureInfo.InvariantCulture);
        }

        // Warning, not Information: a limit firing is either an attack or a budget set too low,
        // and both are things an operator has to see. The partition key is written out because
        // without it the line says only that something was refused, and the first question anyone
        // asks is whether it was one caller or everybody.
        httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(LoggerCategory)
            .LogWarning(
                "Rate limit {Policy} refused {Method} {Path} for {PartitionKey}; retry after {RetryAfter}s.",
                policy,
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                partitionKey,
                retryAfterSeconds);

        await ErrorBody.WriteAsync(
            httpContext,
            ErrorBody.ForCode(httpContext.RequestServices, SharedErrorCodes.RateLimited),
            cancellationToken);
    }
}
