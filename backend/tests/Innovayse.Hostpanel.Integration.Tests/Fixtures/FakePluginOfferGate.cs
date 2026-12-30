using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IPluginOfferGate"/> under which every owner sells: a fake port standing in for the plugin host, for a
/// test that sells the offer of a plugin no folder holds. By default no owner is told about invoices.
/// </summary>
internal sealed class FakePluginOfferGate : IPluginOfferGate
{
    /// <summary>Gets whether every owner takes fulfilment.</summary>
    public bool TakesFulfilment { get; init; }

    /// <summary>Gets whether every owner is installed.</summary>
    public bool Installed { get; init; } = true;

    /// <inheritdoc/>
    public Task<bool> IsSellingAsync(string pluginId, CancellationToken ct) => Task.FromResult(true);

    /// <inheritdoc/>
    public bool NeverFulfils(string pluginId) => !TakesFulfilment;

    /// <inheritdoc/>
    public bool IsInstalled(string pluginId) => Installed;
}
