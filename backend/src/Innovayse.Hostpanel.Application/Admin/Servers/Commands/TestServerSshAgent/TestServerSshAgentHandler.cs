using Hostpanel.Sdk.Packaging.Naming;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Ssh;
using Innovayse.Hostpanel.Domain.Ssh.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Commands.TestServerSshAgent;

/// <summary>
/// Handles <see cref="TestServerSshAgentCommand"/>. Works on disabled settings too, so a server
/// can be verified before it is switched on.
/// </summary>
public sealed class TestServerSshAgentHandler
{
    /// <summary>Data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Provider factory.</summary>
    private readonly ISshKeyProviderFactory _factory;

    /// <summary>The source of the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>The bundles this build ships, for the version the install command installs.</summary>
    private readonly ISshAgentBundles _bundles;

    /// <summary>Initialises the handler.</summary>
    /// <param name="context">Data context.</param>
    /// <param name="factory">Provider factory.</param>
    /// <param name="clock">The source of the current moment.</param>
    /// <param name="bundles">The bundles this build ships, for the version the install command installs.</param>
    public TestServerSshAgentHandler(IHostpanelDbContext context, ISshKeyProviderFactory factory, IClock clock, ISshAgentBundles bundles)
    {
        _context = context;
        _factory = factory;
        _clock = clock;
        _bundles = bundles;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The outcome (an unhealthy agent is a successful check), or <c>SERVER_NOT_FOUND</c>,
    /// <c>SSH_SETTINGS_INCOMPLETE</c>, <c>SSH_MODULE_NOT_SUPPORTED</c>.
    /// </returns>
    public async Task<Result<TestServerSshAgentResultDto>> HandleAsync(TestServerSshAgentCommand cmd, CancellationToken ct)
    {
        var server = await _context.Servers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == cmd.ServerId, ct);
        if (server is null)
        {
            return Result<TestServerSshAgentResultDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_FOUND);
        }

        var settings = await _context.ServerSshSettings.FirstOrDefaultAsync(s => s.ServerId == server.Id, ct);
        if (settings is null || !settings.IsComplete)
        {
            return Result<TestServerSshAgentResultDto>.FailureCode(HostpanelErrorCodes.SSH_SETTINGS_INCOMPLETE);
        }

        var provider = _factory.CreateFor(server.ToSshTarget(settings));
        if (provider is null)
        {
            return Result<TestServerSshAgentResultDto>.FailureCode(HostpanelErrorCodes.SSH_MODULE_NOT_SUPPORTED);
        }

        // The same bundle the setup's install command hands out for this server.
        var latest = _bundles.ServedFor(_factory.AgentProfileFor(server.Module)).Bundle.Version;
        TestServerSshAgentResultDto outcome;
        try
        {
            var info = await provider.PingAsync(ct);
            var outdated = IsOlder(info.Version, latest);

            // The agent must have been installed for this record. An agent with no binding predates
            // bindings (or was installed by hand) and is only accepted when this record has none either.
            outcome = info.Binding == settings.AgentBinding
                ? new TestServerSshAgentResultDto(true, info.Version, null, info.Provider, latest, outdated)
                : new TestServerSshAgentResultDto(false, info.Version, SshProviderFailure.BindingMismatch, info.Provider, latest, outdated);
        }
        catch (SshProviderException ex)
        {
            outcome = new TestServerSshAgentResultDto(false, null, ex.Failure, null, latest, false);
        }

        settings.RecordHealthCheck(outcome.IsHealthy, _clock.UtcNow);
        await _context.SaveChangesAsync(ct);
        return Result<TestServerSshAgentResultDto>.Success(outcome);
    }

    /// <summary>Whether an agent version is older than the served one by semantic version precedence.</summary>
    /// <param name="agent">The version the agent reported.</param>
    /// <param name="served">The version the served bundle carries.</param>
    /// <returns><see langword="false"/> when either text is not a semantic version, since nothing can be told then.</returns>
    private static bool IsOlder(string agent, string served)
    {
        return PluginVersion.TryParse(agent, out var reported)
            && PluginVersion.TryParse(served, out var current)
            && reported.CompareTo(current) < 0;
    }
}
