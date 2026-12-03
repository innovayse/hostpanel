using System.Collections.Concurrent;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IVirtualServerGateway"/> that answers what a test scripts and records every order it received, so a use case test
/// proves what the host asked a platform and what it did with the answer without a plugin. The part of the gateway that talks to a
/// plugin is covered by <c>PanelPluginVirtualServerClientActionsTests</c>; this stands in for it one layer up.
/// </summary>
public sealed class FakeVirtualServerGateway : IVirtualServerGateway
{
    /// <summary>The orders received, in order, whichever operation they were for.</summary>
    private readonly ConcurrentQueue<object> _received = new();

    /// <summary>Gets or sets the refusal every client operation throws instead of answering, when set.</summary>
    public Exception? FailWith { get; set; }

    /// <summary>Gets or sets the root password a rebuild or a reset answers, when the platform generated one; otherwise the one sent is answered.</summary>
    public string? GeneratedPassword { get; set; }

    /// <summary>Gets or sets whether a rebuild or a reset answers that root has no password and the server is reached only with its SSH key.</summary>
    public bool SshKeyOnlyAnswer { get; set; }

    /// <summary>Gets or sets what a create answers; by default a created server with the reference <c>vm-{service id}</c>.</summary>
    public ProvisioningResult? ProvisionAnswer { get; set; }

    /// <summary>Gets or sets what a terminate answers; by default the server is gone, with no removal date.</summary>
    public AccountTermination TerminateAnswer { get; set; } = AccountTermination.Removed;

    /// <summary>Gets or sets the console a console session answers.</summary>
    public VirtualServerConsoleDto Console { get; set; } = new("https://console.example.test/session/abc", TestMoments.Present().AddMinutes(10));

    /// <summary>Gets or sets the reading usage answers.</summary>
    public VirtualServerUsageDto Usage { get; set; } =
        new(VirtualServerState.Running, 12.5, 1024, 2048, 10, 100, 5, 500, TestMoments.Seeded);

    /// <summary>Gets or sets the images the platform lists.</summary>
    public IReadOnlyList<VirtualServerImageDto> Images { get; set; } =
        [new VirtualServerImageDto("img-ubuntu", "Ubuntu 24.04"), new VirtualServerImageDto("img-debian", "Debian 12")];

    /// <summary>Gets or sets the plans the platform lists.</summary>
    public IReadOnlyList<VirtualServerPlanDto> Plans { get; set; } =
        [new VirtualServerPlanDto("Small", 1, 1024, 20480), new VirtualServerPlanDto("Large", null, null, null)];

    /// <summary>Gets or sets the locations the platform lists.</summary>
    public IReadOnlyList<VirtualServerLocationDto> Locations { get; set; } =
        [new VirtualServerLocationDto("eu-1", "Frankfurt, DE", "DE", "Frankfurt", ["Small"]), new VirtualServerLocationDto("us-1", "Newark, US", "US", "Newark", null)];

    /// <summary>Gets or sets the servers the platform holds.</summary>
    public IReadOnlyList<VirtualServerRemoteDto> RemoteServers { get; set; } = [];

    /// <summary>Gets every order received, in order.</summary>
    public IReadOnlyCollection<object> Received => _received;

    /// <inheritdoc/>
    public Task<ProvisioningResult> ProvisionAsync(VirtualServerProvisionOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(ProvisionAnswer ?? ProvisioningResult.Created($"vm-{req.ServiceId}"));
    }

    /// <inheritdoc/>
    public Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct)
    {
        throw new NotSupportedException("The client use cases never suspend.");
    }

    /// <inheritdoc/>
    public Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct)
    {
        throw new NotSupportedException("The client use cases never unsuspend.");
    }

    /// <inheritdoc/>
    public Task<AccountTermination> TerminateAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(TerminateAnswer);
    }

    /// <inheritdoc/>
    public Task ChangePlanAsync(ChangeAccountPackageOrder req, CancellationToken ct)
    {
        throw new NotSupportedException("The client use cases never change the plan.");
    }

    /// <inheritdoc/>
    public Task PowerAsync(VirtualServerPowerOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task PowerOffAsync(VirtualServerOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<VirtualServerPasswordDto> RebuildAsync(VirtualServerRebuildOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(SshKeyOnlyAnswer ? VirtualServerPasswordDto.KeyOnly : new VirtualServerPasswordDto(GeneratedPassword ?? req.RootPassword));
    }

    /// <inheritdoc/>
    public Task<VirtualServerPasswordDto> ResetRootPasswordAsync(ChangeAccountPasswordOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(SshKeyOnlyAnswer ? VirtualServerPasswordDto.KeyOnly : new VirtualServerPasswordDto(GeneratedPassword ?? req.NewPassword));
    }

    /// <inheritdoc/>
    public Task<VirtualServerConsoleDto> CreateConsoleAsync(VirtualServerOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(Console);
    }

    /// <inheritdoc/>
    public Task<VirtualServerUsageDto> GetUsageAsync(VirtualServerOrder req, CancellationToken ct)
    {
        Note(req);
        return Task.FromResult(Usage);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<VirtualServerImageDto>> ListImagesAsync(CancellationToken ct)
    {
        Note(nameof(ListImagesAsync));
        return Task.FromResult(Images);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<VirtualServerPlanDto>> ListPlansAsync(CancellationToken ct)
    {
        Note(nameof(ListPlansAsync));
        return Task.FromResult(Plans);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<VirtualServerLocationDto>> ListLocationsAsync(CancellationToken ct)
    {
        Note(nameof(ListLocationsAsync));
        return Task.FromResult(Locations);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<VirtualServerRemoteDto>> ListServersAsync(CancellationToken ct)
    {
        Note(nameof(ListServersAsync));
        return Task.FromResult(RemoteServers);
    }

    /// <summary>Records an order and throws the scripted failure, if any.</summary>
    /// <param name="order">The order the gateway received.</param>
    private void Note(object order)
    {
        _received.Enqueue(order);
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
