using Innovayse.Hostpanel.Application.Admin.Common;
using Innovayse.Hostpanel.Domain.Settings;

namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>
/// Reads the hosting settings of <see cref="HostingSettingKeys"/>. A missing or unparsable row falls back to the seeded
/// default (no zone) with a warning, so a typo never widens what a plugin may set up. The row is read through
/// <see cref="SettingSource"/>.
/// </summary>
public sealed class HostingSettingsReader
{
    /// <summary>Reads the row and falls back to the default.</summary>
    private readonly SettingSource _source;

    /// <summary>Initializes the reader.</summary>
    /// <param name="source">Reads the row and falls back to the default.</param>
    public HostingSettingsReader(SettingSource source)
    {
        _source = source;
    }

    /// <summary>Reads the operator's shared zones.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The distinct zones, lower case; empty when the operator set none.</returns>
    public async Task<IReadOnlyList<string>> SharedZonesAsync(CancellationToken ct)
    {
        var rows = await _source.ReadRowsAsync([HostingSettingKeys.SharedZones], ct);
        return HostingSettingKeys.ParseZones(_source.Value(rows, HostingSettingKeys.SharedZones));
    }
}
