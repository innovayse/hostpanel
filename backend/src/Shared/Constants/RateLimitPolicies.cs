namespace Innovayse.Hostpanel.Shared.Constants;

/// <summary>
/// The names of the rate-limiting policies an action may opt into with
/// <c>[EnableRateLimiting]</c>.
/// </summary>
/// <remarks>
/// <para>
/// Constants rather than literals because the attribute takes a string and a policy that was
/// never registered does not fail to compile: it throws at first request, on whichever route
/// nobody exercised before deploying.
/// </para>
/// <para>
/// <b>Every name here describes a reason, not a route.</b> There is no <c>login</c> policy and no
/// <c>contact</c> policy, deliberately: a budget named after one endpoint can only be tuned for
/// that endpoint, and the next route with the same risk profile ends up with a near-duplicate
/// policy that drifts from it. Naming the reason means the number is argued once and reused.
/// </para>
/// <para>
/// None of these is the default. Everything is limited by the global limiter whether or not it
/// carries an attribute: see <c>RateLimitingExtensions</c> for why that is the load-bearing
/// part on an API with fifty-eight controllers.
/// </para>
/// </remarks>
public static class RateLimitPolicies
{
    /// <summary>
    /// Endpoints that accept a credential, a one-time code or a reset token. A high request rate
    /// against one of these means guessing, so the budget is small enough to make that pointless
    /// and large enough for a person who mistypes and then recovers.
    /// </summary>
    public const string Auth = "auth";

    /// <summary>
    /// Endpoints where serving one request costs a call to a third-party system: the domain
    /// registrar, a WHOIS server. The budget protects somebody else's quota and bill, not this
    /// server's CPU.
    /// </summary>
    public const string Upstream = "upstream";

    /// <summary>
    /// Anonymous writes that deliver something outside the process: mail through the relay, a
    /// message into the operator's chat. The damage from a flood is an unusable inbox and a
    /// burnt sender reputation, which arrive long before any load problem does.
    /// </summary>
    public const string Strict = "strict";

    /// <summary>
    /// Signed-in changes to a hosting account's SSH keys. Each one opens an SSH connection to a
    /// managed server and rewrites a file there, so it is bounded per user rather than sharing the
    /// anonymous <see cref="Strict"/> budget, which is sized for contact forms.
    /// </summary>
    public const string SshKeys = "ssh-keys";

    /// <summary>
    /// Signed-in actions on a client's virtual server: power, root password, console, usage and the image list. Each one is
    /// a call to the virtual server platform's API, so it is bounded per user rather than sharing the anonymous
    /// <see cref="Strict"/> budget, and the platform's own quota and bill are what the budget protects.
    /// </summary>
    public const string VirtualServer = "virtual-server";

    /// <summary>
    /// A client moving one of their licences to another IP address or host name. Each permit is a call to the licence vendor,
    /// and some vendors charge or cap address changes, so the budget is per user and far tighter than <see cref="Upstream"/>.
    /// </summary>
    public const string LicenceRebind = "licence-rebind";

    /// <summary>
    /// A client wiping one of their services: a reinstall of a hosting account or a rebuild of a virtual server. Each permit erases
    /// everything on the service and is a long platform call, so the budget is per user and far tighter than
    /// <see cref="VirtualServer"/>; a lease per service also keeps a second wipe from starting while one runs.
    /// </summary>
    public const string ServiceWipe = "service-wipe";

    /// <summary>
    /// What a plugin may change on a client's hosting through the host API: websites and databases, and reading what the
    /// server can do. Not a route tier: it is taken inside a plugin call, per plugin and client, because every permit is
    /// an SSH connection to a managed server and a helper that runs for up to a minute.
    /// </summary>
    public const string HostingResources = "hosting-resources";

    /// <summary>
    /// How often a payment plugin's callback may ask the host to read one gateway order. Not a route tier: it is taken
    /// inside a plugin call, per plugin and gateway order, because every permit is a call to the gateway's status API.
    /// </summary>
    public const string PluginOrderRead = "plugin-order-read";

    /// <summary>
    /// Operations whose cost is measured in what they hold rather than how often they are asked
    /// for: report exports, a migration run. Limited by how many may be in flight at once,
    /// because a per-minute budget does not describe the harm.
    /// </summary>
    public const string Concurrent = "concurrent";

    /// <summary>
    /// The ordinary budget of a plugin route that names no tier of its own. Applied by the plugin call filter, not by
    /// <c>[EnableRateLimiting]</c>: the tier belongs to the route the plugin's manifest declares, which only the filter
    /// can read.
    /// </summary>
    public const string PluginDefault = "plugin-default";

    /// <summary>
    /// The tighter budget of a plugin route that is costly or sensitive, such as one that sends messages. Applied by
    /// the plugin call filter, like <see cref="PluginDefault"/>.
    /// </summary>
    public const string PluginStrict = "plugin-strict";

    /// <summary>
    /// The budget of a plugin route that does heavy work and is called rarely, such as a report or an export. Applied by
    /// the plugin call filter, like <see cref="PluginDefault"/>.
    /// </summary>
    public const string PluginHeavy = "plugin-heavy";

    /// <summary>
    /// How many streaming plugin routes one caller may hold open at once. Spent on top of the route's tier, and held until
    /// the response ends, because a stream costs what it holds, not how often it is asked for.
    /// </summary>
    public const string PluginStream = "plugin-stream";

    /// <summary>
    /// The budget of the public callback door of the plugins (<c>/api/plugins/{id}/callback/...</c>), for gateways that
    /// call the panel server to server without a session. Counted per caller address across every plugin and every path,
    /// declared or not, so a refusal tells an installed plugin from an absent one no more than the 404 does. Applied by the
    /// callback filter, like <see cref="PluginDefault"/>.
    /// </summary>
    public const string PluginCallback = "plugin-callback";
}
