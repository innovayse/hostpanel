using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerPluginSettings;

/// <summary>
/// Answers the per-server fields of a module's plugin with what the server has saved: plain values as saved, a secret only
/// as "is set", so a stored secret never reaches a browser.
/// </summary>
public sealed class GetServerPluginSettingsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The per-server fields the module's plugin declares.</summary>
    private readonly IServerPluginSettingsSchema _schema;

    /// <summary>Initializes a new instance of the <see cref="GetServerPluginSettingsHandler"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="schema">The per-server fields the module's plugin declares.</param>
    public GetServerPluginSettingsHandler(IHostpanelDbContext context, IServerPluginSettingsSchema schema)
    {
        _context = context;
        _schema = schema;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The module and the server being edited.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fields in declared order, empty when the module has none, or <c>SERVER_NOT_FOUND</c>.</returns>
    public async Task<Result<IReadOnlyList<ServerPluginSettingDto>>> HandleAsync(GetServerPluginSettingsQuery query, CancellationToken ct)
    {
        var stored = ServerPluginSettings.Empty;
        if (query.ServerId is int serverId)
        {
            var json = await _context.Servers.AsNoTracking()
                .Where(server => server.Id == serverId)
                .Select(server => new { server.PluginSettingsJson })
                .FirstOrDefaultAsync(ct);
            if (json is null)
            {
                return Result<IReadOnlyList<ServerPluginSettingDto>>.FailureCode(HostpanelErrorCodes.SERVER_NOT_FOUND);
            }

            stored = ServerPluginSettings.Parse(json.PluginSettingsJson);
        }

        return Result<IReadOnlyList<ServerPluginSettingDto>>.Success(ServerPluginSettingsRules.ForForm(_schema.For(query.Module), stored));
    }
}
