using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>Implements <see cref="IExternalSignInSettings"/> over the settings table.</summary>
public sealed class ExternalSignInSettings : IExternalSignInSettings
{
    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _db;

    /// <summary>Initializes a new instance of the <see cref="ExternalSignInSettings"/> class.</summary>
    /// <param name="db">The database.</param>
    public ExternalSignInSettings(IHostpanelDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc/>
    public async Task<ExternalSignInPolicy> ReadAsync(CancellationToken ct)
    {
        var keys = new[] { SignInSettingKeys.AllowEmailLink, SignInSettingKeys.AllowRegistration };
        var settings = await _db.Settings.AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        return new ExternalSignInPolicy(
            SignInSettingKeys.IsOn(settings.GetValueOrDefault(SignInSettingKeys.AllowEmailLink)),
            SignInSettingKeys.IsOn(settings.GetValueOrDefault(SignInSettingKeys.AllowRegistration)));
    }
}
