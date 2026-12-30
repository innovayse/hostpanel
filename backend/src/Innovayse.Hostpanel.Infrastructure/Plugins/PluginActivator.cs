using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Activates a loaded plugin as an SDK contract, gated by the admin-configured settings rather than static
/// appsettings. Settings are read fresh on every call, so a credential edited or a plugin switched off in
/// the admin panel takes effect on the next call, without an API restart.
/// </summary>
/// <remarks>
/// <para>
/// The one place a loaded plugin becomes an instance. Every plugin resolver (payment, fulfilment, identity)
/// and the hosted plugin runner go through it, so the gates a plugin passes before its code runs (it really
/// implements the contract, the admin switched it on, its required settings are stored) and the
/// configuration it is handed are the same for every plugin type and cannot drift between copies.
/// </para>
/// <para>
/// A plugin sees only its own configuration: the host's <c>integration:{id}</c> section with the
/// admin-saved <c>integration:{id}:*</c> settings layered over it. Nothing else from the host's
/// configuration (connection strings, signing keys, other integrations) is handed over. The SDK's base
/// classes read <c>integration:{id}:{key}</c> by its full path, so the plugin receives a configuration
/// holding just that section under its full path rather than a relative <see cref="IConfigurationSection"/>,
/// which would make every such read miss.
/// </para>
/// </remarks>
public sealed class PluginActivator
{
    /// <summary>The data context, used to read the plugin's current settings rows.</summary>
    private readonly AppDbContext _db;

    /// <summary>Decrypts the stored secret fields before they reach the plugin.</summary>
    private readonly ISecretSettingCipher _cipher;

    /// <summary>
    /// Service provider used to construct the plugin instance with its other dependencies. The plugin type is
    /// loaded from a folder at run time, so its constructor is only known then; that is why Wolverine takes this
    /// activator from the container rather than building it (see <c>MessagingRegistration</c>).
    /// </summary>
    private readonly IServiceProvider _serviceProvider;

    /// <summary>Host application configuration; only the plugin's own section is ever read from it.</summary>
    private readonly IConfiguration _hostConfiguration;

    /// <summary>Structured logger: a misconfigured plugin is left out silently otherwise, so each such gate logs why.</summary>
    private readonly ILogger<PluginActivator> _logger;

    /// <summary>Tells whether a plugin's data migration is still pending, which keeps the plugin from being activated.</summary>
    private readonly IPluginRegistry _registry;

    /// <summary>Marks each plugin instance as in use until this scope ends, which is what a reload waits for before it unloads a version.</summary>
    private readonly PluginUsageLeases _leases;

    /// <summary>Initializes a new instance of the <see cref="PluginActivator"/> class.</summary>
    /// <param name="db">The data context, used to read the plugin's current settings rows.</param>
    /// <param name="cipher">Decrypts the stored secret fields before they reach the plugin.</param>
    /// <param name="serviceProvider">Service provider used to construct the plugin instance with its other dependencies.</param>
    /// <param name="hostConfiguration">Host application configuration; only the plugin's own section is ever read from it.</param>
    /// <param name="registry">Tells whether a plugin's data migration is still pending, which keeps the plugin from being activated.</param>
    /// <param name="leases">Marks each plugin instance as in use until this scope ends, which is what a reload waits for before it unloads a version.</param>
    /// <param name="logger">Structured logger: a misconfigured plugin is left out silently otherwise, so each such gate logs why.</param>
    public PluginActivator(
        AppDbContext db,
        ISecretSettingCipher cipher,
        IServiceProvider serviceProvider,
        IConfiguration hostConfiguration,
        IPluginRegistry registry,
        PluginUsageLeases leases,
        ILogger<PluginActivator> logger)
    {
        _registry = registry;
        _leases = leases;
        _db = db;
        _cipher = cipher;
        _serviceProvider = serviceProvider;
        _hostConfiguration = hostConfiguration;
        _logger = logger;
    }

    /// <summary>
    /// Activates <paramref name="plugin"/> as <typeparamref name="TContract"/> when its implementation
    /// implements the contract, the admin has enabled it and every required setting is stored.
    /// </summary>
    /// <typeparam name="TContract">The SDK contract the caller is going to call the plugin through.</typeparam>
    /// <param name="plugin">The loaded plugin, as the plugin loader registered it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The outcome and, when it is <see cref="PluginActivationOutcome.Activated"/>, the instance. A contract
    /// mismatch and a missing required setting are logged here as warnings; a disabled plugin is not, because
    /// for some callers that is the normal state and only the caller knows whether it is worth a line.
    /// </returns>
    /// <exception cref="InvalidOperationException">The plugin's constructor cannot be satisfied from the container.</exception>
    public async Task<PluginActivation<TContract>> ActivateAsync<TContract>(LoadedPlugin plugin, CancellationToken ct)
        where TContract : class
    {
        var prepared = await PrepareAsync<TContract>(plugin, ct);
        return new PluginActivation<TContract>(prepared.PluginId, prepared.Outcome, prepared.Create?.Invoke());
    }

    /// <summary>
    /// Runs every gate <see cref="ActivateAsync{TContract}"/> runs, up to but not including building the plugin, so
    /// a caller can decide whether the plugin may be used before any plugin code, its constructor included, runs.
    /// </summary>
    /// <typeparam name="TContract">The SDK contract the caller is going to call the plugin through.</typeparam>
    /// <param name="plugin">The loaded plugin, as the plugin loader registered it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The outcome and, when it is <see cref="PluginActivationOutcome.Activated"/>, the function that builds the
    /// plugin from the configuration read here. Gates are logged exactly as <see cref="ActivateAsync{TContract}"/>
    /// logs them.
    /// </returns>
    public Task<PreparedPluginActivation<TContract>> PrepareAsync<TContract>(LoadedPlugin plugin, CancellationToken ct)
        where TContract : class
    {
        return PrepareAsync<TContract>(plugin, gateOnMigration: true, LogLevel.Warning, ct);
    }

    /// <summary>
    /// <see cref="PrepareAsync{TContract}(LoadedPlugin, CancellationToken)"/> for a caller that only asks whether the plugin
    /// would activate, on a path anyone can call as often as they like: what is wrong with the plugin is logged at debug level.
    /// </summary>
    /// <typeparam name="TContract">The contract asked about.</typeparam>
    /// <param name="plugin">The loaded plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The prepared activation; nothing is constructed.</returns>
    public Task<PreparedPluginActivation<TContract>> ProbeAsync<TContract>(LoadedPlugin plugin, CancellationToken ct)
        where TContract : class
    {
        return PrepareAsync<TContract>(plugin, gateOnMigration: true, LogLevel.Debug, ct);
    }

    /// <summary>
    /// Activates a plugin as <typeparamref name="TContract"/> for its own migration hook, which is the one caller that
    /// must reach a plugin the migration gate keeps from everyone else. Every other gate still applies.
    /// </summary>
    /// <typeparam name="TContract">The SDK contract of the migration hook.</typeparam>
    /// <param name="plugin">The loaded plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome and, when it is <see cref="PluginActivationOutcome.Activated"/>, the instance.</returns>
    internal async Task<PluginActivation<TContract>> ActivateForMigrationAsync<TContract>(LoadedPlugin plugin, CancellationToken ct)
        where TContract : class
    {
        var prepared = await PrepareAsync<TContract>(plugin, gateOnMigration: false, LogLevel.Warning, ct);
        return new PluginActivation<TContract>(prepared.PluginId, prepared.Outcome, prepared.Create?.Invoke());
    }

    /// <summary>The gates both entry points share.</summary>
    /// <typeparam name="TContract">The SDK contract the caller is going to call the plugin through.</typeparam>
    /// <param name="plugin">The loaded plugin.</param>
    /// <param name="gateOnMigration">Whether a plugin with a pending data migration is refused.</param>
    /// <param name="refusalLevel">Level a refusal is logged at.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome and the deferred build.</returns>
    private async Task<PreparedPluginActivation<TContract>> PrepareAsync<TContract>(
        LoadedPlugin plugin, bool gateOnMigration, LogLevel refusalLevel, CancellationToken ct)
        where TContract : class
    {
        var id = plugin.Manifest.Id;

        // Manifest.Type is only a JSON claim the plugin author made; it says nothing about the CLR type
        // actually loaded. Verify the implementation really implements the contract before trusting it far
        // enough to construct and cast it below: a mistyped third-party manifest must leave the plugin out,
        // not throw an InvalidCastException out of the caller's path.
        if (!typeof(TContract).IsAssignableFrom(plugin.ImplementationType))
        {
            _logger.Log(
                refusalLevel,
                "Plugin '{Module}' declares Type={ManifestType} but its implementation type '{ImplementationType}' "
                    + "does not implement {InterfaceType}.",
                id, plugin.Manifest.Type, plugin.ImplementationType, typeof(TContract).Name);
            return new PreparedPluginActivation<TContract>(id, PluginActivationOutcome.ContractNotImplemented, null);
        }

        // Fails closed: an upgraded plugin whose migration has not succeeded would run new code on old data. Checked
        // before any settings are read, so the gate costs a memory lookup. Lifted by the migration, not by the operator.
        if (gateOnMigration && _registry.IsMigrationPending(id))
        {
            _logger.Log(refusalLevel, "Plugin '{Module}' is not activated: its data migration after the upgrade has not succeeded yet.", id);
            return new PreparedPluginActivation<TContract>(id, PluginActivationOutcome.MigrationPending, null);
        }

        var values = await ReadConfigurationAsync(plugin.Manifest, ct);

        if (!values.TryGetValue(IntegrationSettingKeys.EnabledKey(id), out var isEnabled)
            || !string.Equals(isEnabled, IntegrationSettingKeys.EnabledValue, StringComparison.OrdinalIgnoreCase))
        {
            return new PreparedPluginActivation<TContract>(id, PluginActivationOutcome.Disabled, null);
        }

        // After the switch, so a plugin the admin left off is not logged as broken on every call. A declared capability
        // is a claim like the type: a Fulfilment plugin that says "endpoints" but does not
        // implement IPluginEndpoints is refused for every contract, so it neither sells nor serves half of itself (#818).
        var unimplemented = UnimplementedCapability(plugin);
        if (unimplemented is not null)
        {
            _logger.Log(
                refusalLevel,
                "Plugin '{Module}' declares the capability '{Capability}' but its implementation type '{ImplementationType}' "
                    + "does not implement it.",
                id, unimplemented, plugin.ImplementationType);
            return new PreparedPluginActivation<TContract>(id, PluginActivationOutcome.CapabilityNotImplemented, null);
        }

        foreach (var field in plugin.Manifest.GetSettings())
        {
            if (!field.Required)
            {
                continue;
            }

            if (!values.TryGetValue(IntegrationSettingKeys.FieldKey(id, field.Key), out var fieldValue)
                || string.IsNullOrWhiteSpace(fieldValue))
            {
                _logger.Log(refusalLevel, "Plugin '{Module}' is missing required setting '{Field}'.", id, field.Key);
                return new PreparedPluginActivation<TContract>(id, PluginActivationOutcome.RequiredSettingMissing, null);
            }
        }

        var composed = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        // Deferred: the plugin's constructor is its own code, and a caller that has not yet authorised the request
        // must be able to learn "enabled and configured" without running it.
        return new PreparedPluginActivation<TContract>(
            id,
            PluginActivationOutcome.Activated,
            () =>
            {
                // Checked again here, atomically with the count a reload drains: the migration gate above may have been
                // passed just before a reload closed this version.
                if (!_leases.TryHold(plugin.Usage))
                {
                    throw new InvalidOperationException($"Plugin '{id}' is being reloaded and takes no new call until it is back.");
                }

                return (TContract)ActivatorUtilities.CreateInstance(
                    _serviceProvider, plugin.ImplementationType, ConstructorArguments(plugin.ImplementationType, composed, id));
            },
            values);
    }

    /// <summary>
    /// Picks the arguments the plugin's constructor can take from the host: its own configuration and, for a plugin that asks
    /// for it, its plugin-wide store. <see cref="ActivatorUtilities"/> refuses an argument no constructor parameter accepts,
    /// so a plugin that takes only <see cref="IConfiguration"/> must not be handed a store it never asked for.
    /// </summary>
    /// <param name="implementation">The plugin's implementation type.</param>
    /// <param name="composed">The configuration composed for this plugin alone.</param>
    /// <param name="id">The id of the plugin being activated.</param>
    /// <returns>The arguments to pass; the store is built only when a public constructor takes <see cref="IPluginStore"/>.</returns>
    private object[] ConstructorArguments(Type implementation, IConfiguration composed, string id)
    {
        var arguments = new List<object> { composed };

        if (AcceptsConstructorParameter(implementation, typeof(PluginWideStore)))
        {
            arguments.Add(PluginWideStoreOf(id));
        }

        return [.. arguments];
    }

    /// <summary>Whether a public constructor of a type has a parameter a given argument type can fill.</summary>
    /// <param name="implementation">The type whose constructors are read.</param>
    /// <param name="argument">The type of the argument on offer.</param>
    /// <returns><see langword="true"/> when some public constructor parameter is assignable from <paramref name="argument"/>.</returns>
    private static bool AcceptsConstructorParameter(Type implementation, Type argument)
    {
        return implementation.GetConstructors()
            .Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType.IsAssignableFrom(argument)));
    }

    /// <summary>
    /// Builds the plugin-wide store a plugin may take as <see cref="IPluginStore"/> in its constructor: bound to this plugin's
    /// id and to no client, with a data context of its own for every operation, so it reads and writes the same rows as a call store without a client and never a client's rows
    /// or another plugin's. Its limits are the call store's, and its rows are the ones the plugin purge removes.
    /// </summary>
    /// <param name="id">The id of the plugin being activated.</param>
    /// <returns>The store; a plugin whose constructor does not ask for it simply never sees it.</returns>
    private PluginWideStore PluginWideStoreOf(string id)
    {
        // Its own context per operation, never _db: a store write must not save what the caller has staged there.
        return new PluginWideStore(id, _serviceProvider.GetRequiredService<IServiceScopeFactory>());
    }

    /// <summary>Finds the first capability the manifest declares that the implementation type does not implement.</summary>
    /// <param name="plugin">The loaded plugin.</param>
    /// <returns>The capability name, or <see langword="null"/> when every declared capability is implemented.</returns>
    private static string? UnimplementedCapability(LoadedPlugin plugin)
    {
        return PluginCapabilityRules.FirstUnimplemented(plugin.Manifest, plugin.ImplementationType);
    }

    /// <summary>
    /// Builds the configuration values one plugin may see: the host's own section for it, with the plugin's
    /// settings rows, decrypted, layered over it, and the manifest's default for each setting still unset.
    /// </summary>
    /// <param name="manifest">The plugin's manifest: its id names the section and rows read, its settings give the defaults.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Full-path keys (<c>integration:{id}:{key}</c>) to their values, compared case-insensitively.</returns>
    private async Task<Dictionary<string, string?>> ReadConfigurationAsync(PluginManifest manifest, CancellationToken ct)
    {
        var id = manifest.Id;

        // The host's own section for this plugin, keys kept under their full path.
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in _hostConfiguration.GetSection(IntegrationSettingKeys.Section(id)).AsEnumerable())
        {
            if (value is not null)
            {
                values[key] = value;
            }
        }

        // Only this plugin's rows, filtered in SQL; read-only, so no tracking is needed.
        var prefix = IntegrationSettingKeys.Prefix(id);
        var settings = await _db.Settings.AsNoTracking()
            .Where(s => s.Key.StartsWith(prefix))
            .ToListAsync(ct);
        foreach (var setting in settings)
        {
            values[setting.Key] = _cipher.Reveal(setting.Value);
        }

        // A setting the admin has not set takes the manifest's default, so the plugin, the required check and the
        // admin form all see the same value.
        foreach (var declared in manifest.GetSettings())
        {
            var key = IntegrationSettingKeys.FieldKey(id, declared.Key);
            if (declared.Default is not null && (!values.TryGetValue(key, out var stored) || string.IsNullOrWhiteSpace(stored)))
            {
                values[key] = declared.Default;
            }
        }

        return values;
    }
}
