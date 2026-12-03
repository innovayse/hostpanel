using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.SignIn;
using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Resolves the usable sign-in plugins through <see cref="PluginActivator"/>: a loaded plugin whose manifest declares
/// <see cref="PluginCapabilities.SignIn"/>, switched on, fully configured, implementing <see cref="ISignInPlugin"/>, whose
/// provider key has the SDK's shape and which reports <see cref="ISignInPlugin.IsConfigured"/>. Two plugins that claim one
/// provider key are both refused and logged by plugin id, so a key never silently changes owner.
/// </summary>
public sealed partial class SignInPluginResolver : ISignInPluginResolver
{
    /// <summary>Turns each sign-in plugin into an instance once its settings allow it.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Registry of plugins loaded at startup.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Logs refused plugins by id; never a provider value.</summary>
    private readonly ILogger<SignInPluginResolver> _logger;

    /// <summary>The plugins resolved for this scope; <see langword="null"/> until asked.</summary>
    private IReadOnlyList<ActiveSignInPlugin>? _active;

    /// <summary>Initializes a new instance of the <see cref="SignInPluginResolver"/> class.</summary>
    /// <param name="activator">Turns each sign-in plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of plugins loaded at startup.</param>
    /// <param name="logger">Logs refused plugins by id.</param>
    public SignInPluginResolver(PluginActivator activator, PluginRegistry registry, ILogger<SignInPluginResolver> logger)
    {
        _activator = activator;
        _registry = registry;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ActiveSignInPlugin>> ResolveAllAsync(CancellationToken ct)
    {
        if (_active is not null)
        {
            return _active;
        }

        var candidates = new List<ActiveSignInPlugin>();
        var declaring = _registry.LoadedPlugins
            .Where(plugin => plugin.Manifest.Declares(PluginCapabilities.SignIn))
            .OrderBy(plugin => plugin.Manifest.Id, StringComparer.Ordinal);
        foreach (var plugin in declaring)
        {
            var activation = await _activator.ActivateAsync<ISignInPlugin>(plugin, ct);
            if (activation.Instance is not { } instance)
            {
                continue;
            }

            string providerKey;
            bool configured;
            try
            {
                providerKey = instance.ProviderKey;
                configured = instance.IsConfigured;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning("Sign-in plugin {PluginId} failed to report its provider: {ExceptionType}.", plugin.Manifest.Id, ex.GetType().Name);
                continue;
            }

            if (providerKey is null || !ProviderKeyRegex().IsMatch(providerKey))
            {
                _logger.LogWarning("Sign-in plugin {PluginId} reports a provider key the host does not accept.", plugin.Manifest.Id);
                continue;
            }

            if (configured)
            {
                candidates.Add(new ActiveSignInPlugin(
                    plugin.Manifest.Id, providerKey, plugin.Manifest.Name, plugin.Icon is not null, instance));
            }
        }

        var active = new List<ActiveSignInPlugin>();
        foreach (var group in candidates.GroupBy(c => c.ProviderKey, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            if (group.Count() > 1)
            {
                _logger.LogWarning(
                    "Sign-in plugins {PluginIds} claim one provider key; none of them is offered.",
                    string.Join(", ", group.Select(g => g.PluginId)));
                continue;
            }

            active.Add(group.First());
        }

        _active = active;
        return _active;
    }

    /// <inheritdoc/>
    public async Task<ActiveSignInPlugin?> ResolveAsync(string providerKey, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(providerKey);

        var all = await ResolveAllAsync(ct);
        return all.FirstOrDefault(p => string.Equals(p.ProviderKey, providerKey, StringComparison.Ordinal));
    }

    /// <summary>The SDK's provider key shape: 1 to 32 characters of a-z, 0-9 and -.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"\A[a-z0-9-]{1,32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProviderKeyRegex();
}
