using System.Collections.Concurrent;
using Hostpanel.Sdk.Plugins.Fraud;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// A fraud scoring plugin whose answer a test sets through <see cref="Script"/>, keyed by plugin id, because the activator
/// builds a new instance on every call. It records each context it is asked, by plugin id.
/// </summary>
internal sealed class ScriptedFraudScoringPlugin : IFraudScoringPlugin
{
    /// <summary>What a plugin of a given id does when asked; one missing answers <see langword="null"/>.</summary>
    public static readonly ConcurrentDictionary<string, Func<CancellationToken, Task<FraudScore?>>> Script = new();

    /// <summary>The contexts each plugin id was asked, in order.</summary>
    public static readonly ConcurrentDictionary<string, ConcurrentQueue<FraudScoringContext>> Asked = new();

    /// <summary>The id of the plugin this instance is, read from its composed configuration.</summary>
    private readonly string _id;

    /// <summary>Initializes the fake from the configuration the activator composed.</summary>
    /// <param name="configuration">The plugin's configuration; the one section under <c>integration</c> is the plugin id.</param>
    public ScriptedFraudScoringPlugin(IConfiguration configuration)
    {
        _id = configuration.GetSection("integration").GetChildren().Single().Key;
    }

    /// <inheritdoc/>
    public Task<FraudScore?> ScoreAsync(FraudScoringContext context, CancellationToken ct)
    {
        Asked.GetOrAdd(_id, _ => new ConcurrentQueue<FraudScoringContext>()).Enqueue(context);
        return Script.TryGetValue(_id, out var answer) ? answer(ct) : Task.FromResult<FraudScore?>(null);
    }
}
