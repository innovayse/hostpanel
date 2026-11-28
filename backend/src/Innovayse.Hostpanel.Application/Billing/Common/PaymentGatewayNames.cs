using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// The one place a stored gateway id is given a readable name, for every list, detail and document that shows a payment
/// method. A gateway plugin records a payment under its plugin id, and that plugin may no longer be installed, so the
/// name is taken from the installed payment plugin, then from the plugin registry's listing of that id, and last from
/// the id itself made readable. The built-in methods (<see cref="PaymentMethodNames"/>) are not named here: each reader
/// translates them into its own language.
/// </summary>
public sealed class PaymentGatewayNames
{
    /// <summary>The characters a plugin id separates its words with.</summary>
    private static readonly char[] WordSeparators = ['_', '-', '.'];

    /// <summary>The built-in methods, which are translated by the reader and never named here.</summary>
    private static readonly HashSet<string> BuiltInMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        PaymentMethodNames.Card,
        PaymentMethodNames.BankTransfer,
        PaymentMethodNames.Manual,
        PaymentMethodNames.CreditBalance,
        PaymentMethodNames.NoCharge,
    };

    /// <summary>The loaded plugins, whose payment manifests name the installed gateways.</summary>
    private readonly IPluginRegistry _plugins;

    /// <summary>The plugin registry, whose listing names a gateway that is not installed.</summary>
    private readonly IPluginRegistryClient _registry;

    /// <summary>Initializes the namer.</summary>
    /// <param name="plugins">The loaded plugins, whose payment manifests name the installed gateways.</param>
    /// <param name="registry">The plugin registry, whose listing names a gateway that is not installed.</param>
    public PaymentGatewayNames(IPluginRegistry plugins, IPluginRegistryClient registry)
    {
        _plugins = plugins;
        _registry = registry;
    }

    /// <summary>Names stored gateway ids. Built-in methods and blank values are left out of the answer.</summary>
    /// <param name="methods">The stored payment methods to name, any case.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The readable name of each gateway id, keyed by the id as given, compared without case.</returns>
    public async Task<IReadOnlyDictionary<string, string>> NameAsync(IReadOnlyCollection<string> methods, CancellationToken ct)
    {
        var gateways = methods
            .Where(m => !string.IsNullOrWhiteSpace(m) && !IsBuiltIn(m))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (gateways.Count == 0)
        {
            return names;
        }

        foreach (var manifest in _plugins.GetLoadedManifests().Where(m => m.Type == PluginType.Payment))
        {
            var id = gateways.FirstOrDefault(g => string.Equals(g, manifest.Id, StringComparison.OrdinalIgnoreCase));
            if (id is not null)
            {
                names[id] = manifest.Name;
            }
        }

        var missing = gateways.Where(g => !names.ContainsKey(g)).ToList();
        if (missing.Count > 0)
        {
            // Plugin ids are lower case in the registry; a registry that is switched off or unreachable leaves every
            // missing id to the readable fallback below.
            var listed = await _registry.GetLatestAsync(missing.Select(g => g.ToLowerInvariant()).ToList(), ct);
            if (listed.IsSuccess)
            {
                foreach (var plugin in listed.Value ?? [])
                {
                    var id = missing.FirstOrDefault(g => string.Equals(g, plugin.Id, StringComparison.OrdinalIgnoreCase));
                    if (id is not null && !string.IsNullOrWhiteSpace(plugin.Name))
                    {
                        names[id] = plugin.Name;
                    }
                }
            }
        }

        foreach (var id in gateways.Where(g => !names.ContainsKey(g)))
        {
            names[id] = Humanise(id);
        }

        return names;
    }

    /// <summary>Tells whether a stored method is one of the built-in methods, which the reader translates itself.</summary>
    /// <param name="method">The stored payment method.</param>
    /// <returns><see langword="true"/> for a built-in method.</returns>
    private static bool IsBuiltIn(string method) => BuiltInMethods.Contains(method);

    /// <summary>Makes a plugin id readable: its words split on the separators, each one starting with a capital.</summary>
    /// <param name="id">The plugin id, for example <c>example_gateway</c>.</param>
    /// <returns>The readable form, for example <c>Example Gateway</c>; the id as given when it holds no word.</returns>
    private static string Humanise(string id)
    {
        var words = id
            .Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..])
            .ToList();
        return words.Count == 0 ? id : string.Join(' ', words);
    }
}
