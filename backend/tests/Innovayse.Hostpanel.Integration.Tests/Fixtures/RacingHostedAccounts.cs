using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A panel that removes the account and, while doing so, lets another change of the service be saved (it turns
/// auto-renew off), so the caller's save of the termination loses its concurrency token.
/// </summary>
/// <remarks>Registered as one instance, so the handler's generated code needs no service location; the test sets
/// <see cref="Scopes"/> once the host is built.</remarks>
public sealed class RacingHostedAccounts : IHostedAccountOperations
{
    /// <summary>Gets or sets what opens the scope the other change is saved through.</summary>
    public IServiceScopeFactory? Scopes { get; set; }

    /// <inheritdoc/>
    public Task<HostedAccountOutcome> SuspendAsync(HostedAccountSuspension input, CancellationToken ct) =>
        Task.FromResult(HostedAccountOutcome.Updated);

    /// <inheritdoc/>
    public Task<HostedAccountOutcome> UnsuspendAsync(HostedAccountUnsuspension input, CancellationToken ct) =>
        Task.FromResult(HostedAccountOutcome.Updated);

    /// <inheritdoc/>
    public async Task<HostedAccountTerminationResult> TerminateAsync(HostedAccountTermination input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var scope = (Scopes ?? throw new InvalidOperationException("Scopes is not set.")).CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await context.ClientServices.Where(s => s.Id == input.Account.ServiceId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.AutoRenew, false), ct);
        return new HostedAccountTerminationResult(HostedAccountOutcome.Updated);
    }
}
