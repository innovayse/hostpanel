using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// Loads the candidate servers for a provisioning run and hands them, with the fill type, to
/// <see cref="ServerFillPolicy"/>, which decides which one receives the account.
/// </summary>
public sealed class ServerSelector : IServerSelector
{
    /// <summary>The module's data context, for loading candidate servers and groups.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes which server was chosen, or why none was.</summary>
    private readonly ILogger<ServerSelector> _logger;

    /// <summary>Initializes the selector.</summary>
    /// <param name="context">The module's data context, for loading candidate servers and groups.</param>
    /// <param name="logger">Writes which server was chosen, or why none was.</param>
    public ServerSelector(IHostpanelDbContext context, ILogger<ServerSelector> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Selects the best available server from all servers on any of the given modules.
    /// </summary>
    /// <param name="modules">The server modules a server may be on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How to reach the selected server, or null if none are eligible.</returns>
    public async Task<ServerConnectionDto?> SelectAsync(IReadOnlyCollection<string> modules, CancellationToken ct)
    {
        // Ordered by name because the policy keeps the given order when two servers tie on every key.
        // With no group there is no fill type, so the least full server is chosen.
        var servers = await _context.Servers
            .AsNoTracking()
            .OfModules(modules)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);
        return Choose(servers, ServerFillType.LeastFull);
    }

    /// <summary>Lists which of the given modules have at least one enabled server.</summary>
    /// <param name="modules">The modules to look for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The modules, among <paramref name="modules"/>, that some enabled server is on.</returns>
    public async Task<IReadOnlyCollection<string>> ModulesInUseAsync(IReadOnlyCollection<string> modules, CancellationToken ct)
    {
        var inUse = await _context.Servers
            .AsNoTracking()
            .Where(s => !s.IsDisabled)
            .OfModules(modules)
            .Select(s => s.Module.ToLower())
            .Distinct()
            .ToListAsync(ct);

        // Answered in the spelling the caller asked in: a server stored as ExamplePanel and one stored as examplepanel are one module.
        return modules.Where(module => inUse.Contains(module.ToLowerInvariant())).ToList();
    }

    /// <summary>
    /// Selects the best available server from a specific server group, among its servers on any of
    /// the given modules.
    /// </summary>
    /// <param name="groupId">The server group identifier.</param>
    /// <param name="modules">The server modules a server may be on; a group member on any other is skipped.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How to reach the selected server, or null if none are eligible.</returns>
    public async Task<ServerConnectionDto?> SelectFromGroupAsync(int groupId, IReadOnlyCollection<string> modules, CancellationToken ct)
    {
        var group = await _context.ServerGroups
            .AsNoTracking()
            .Include(g => g.Servers)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct);

        if (group is null)
        {
            _logger.LogWarning("Server group {GroupId} not found", groupId);
            return null;
        }

        // Ordered by name so the group's fill type sees a stable order when servers tie on every key.
        return Choose(group.Servers.Where(s => modules.Any(module => ServerModules.Same(module, s.Module))).OrderBy(s => s.Name), group.FillType);
    }

    /// <summary>
    /// Applies the fill policy and logs the outcome.
    /// </summary>
    /// <param name="servers">Candidate servers to choose from.</param>
    /// <param name="fillType">How the servers are filled, from the group or least full when there is none.</param>
    /// <returns>How to reach the chosen server, or null if none qualify.</returns>
    private ServerConnectionDto? Choose(IEnumerable<Server> servers, ServerFillType fillType)
    {
        var selected = ServerFillPolicy.SelectBest(servers, fillType);
        if (selected is null)
        {
            _logger.LogWarning("No eligible servers available for provisioning ({FillType})", fillType);
            return null;
        }

        _logger.LogInformation(
            "Selected server {ServerName} (id={ServerId}) by {FillType}, {Accounts}/{Max} accounts ({Fill:P1} full)",
            selected.Name,
            selected.Id,
            fillType,
            selected.AccountsCount ?? 0,
            selected.MaxAccounts?.ToString() ?? "unlimited",
            ServerFillPolicy.FillRatio(selected));

        return selected.ToConnection();
    }
}
