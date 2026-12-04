using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>Default <see cref="IHostedAccountOperations"/>.</summary>
public sealed class HostedAccountOperations : IHostedAccountOperations
{
    /// <summary>Reads the server the service's account lives on from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Sends each call to the panel or the virtual server platform of that server.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Records a panel failure, whose detail never reaches a caller.</summary>
    private readonly ILogger<HostedAccountOperations> _logger;

    /// <summary>Keeps the call from running while another lifecycle call of the same service is in flight.</summary>
    private readonly ServiceLifecycleGuard _lifecycle;

    /// <summary>Initializes the operations.</summary>
    /// <param name="bus">Reads the server the service's account lives on from the Admin module.</param>
    /// <param name="router">Sends each call to the panel or the virtual server platform of that server.</param>
    /// <param name="logger">Records a panel failure, whose detail never reaches a caller.</param>
    /// <param name="lifecycle">Keeps the call from running while another lifecycle call of the same service is in flight.</param>
    public HostedAccountOperations(
        IMessageBus bus,
        ServiceProvisioningRouter router,
        ILogger<HostedAccountOperations> logger,
        ServiceLifecycleGuard lifecycle)
    {
        _bus = bus;
        _router = router;
        _logger = logger;
        _lifecycle = lifecycle;
    }

    /// <inheritdoc/>
    public Task<HostedAccountOutcome> SuspendAsync(HostedAccountSuspension input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return RunAsync(
            input.Account,
            (server, provisioningRef) => _router.SuspendAsync(
                server, new SuspendAccountOrder(input.Account.ServiceId, provisioningRef, input.Reason), ct),
            HostedAccountOperation.Suspend,
            ct);
    }

    /// <inheritdoc/>
    public Task<HostedAccountOutcome> UnsuspendAsync(HostedAccountUnsuspension input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return RunAsync(
            input.Account,
            (server, provisioningRef) => _router.UnsuspendAsync(
                server, new UnsuspendAccountOrder(input.Account.ServiceId, provisioningRef), ct),
            HostedAccountOperation.Unsuspend,
            ct);
    }

    /// <inheritdoc/>
    public async Task<HostedAccountTerminationResult> TerminateAsync(HostedAccountTermination input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);

        AccountTermination? termination = null;
        var outcome = await RunAsync(
            input.Account,
            async (server, provisioningRef) => termination = await _router.TerminateAsync(
                server, new TerminateAccountOrder(input.Account.ServiceId, provisioningRef, input.Reason), ct),
            HostedAccountOperation.Terminate,
            ct);
        return new HostedAccountTerminationResult(outcome, termination?.RemovalScheduledAt);
    }

    /// <summary>Finds the account's server, sends one call to its panel and logs a failure.</summary>
    /// <param name="account">The account acted on.</param>
    /// <param name="call">The call, given the account's server and its provisioning reference.</param>
    /// <param name="operation">Which operation this is, for the log line.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome of the call.</returns>
    private async Task<HostedAccountOutcome> RunAsync(
        HostedAccountTarget account,
        Func<ServerConnectionDto, string, Task> call,
        HostedAccountOperation operation,
        CancellationToken ct)
    {
        if (account.ProvisioningRef is not { } provisioningRef)
        {
            return HostedAccountOutcome.NoAccount;
        }

        var server = await _bus.FindServerAsync(account.ServerId, ct);
        if (server is null)
        {
            return HostedAccountOutcome.NoAccount;
        }

        // A provider counts an account already in the wanted state as success, so a failure here is a real one: access denied, an
        // unreachable host or a module with no provider. PanelCall logs it (the panel's own code when it refused with one) rather
        // than swallowing it, and the provider's own message stays in the log and never reaches a caller; the outcome is only
        // Failed, because the account may now be out of step with the platform.
        // Never two lifecycle calls of one service at once (a terminate racing a create would miss the server the create is making):
        // a call that finds another in flight sends nothing and answers Failed, so its caller keeps the record as it was and may retry.
        var outcome = await _lifecycle.RunAsync(
            account.ServiceId,
            () => PanelCall.RunAsync(
                () => call(server, provisioningRef),
                _logger,
                $"{operation} of the hosting account",
                account.ServiceId,
                server.Id,
                ct,
                UpstreamFailedCode(operation)),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING),
            ct);
        if (outcome.ErrorCode == HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING)
        {
            _logger.LogWarning(
                "{Operation} of the hosting account of service {ServiceId} was not sent: another lifecycle call of the service is in flight.",
                operation, account.ServiceId);
            return HostedAccountOutcome.Busy;
        }

        return outcome.IsSuccess ? HostedAccountOutcome.Updated : HostedAccountOutcome.Failed;
    }

    /// <summary>Names the generic failure code of an operation, which only the log carries here.</summary>
    /// <param name="operation">Which operation failed.</param>
    /// <returns>The code the staff command of that operation answers for a failed call.</returns>
    private static string UpstreamFailedCode(HostedAccountOperation operation)
    {
        return operation switch
        {
            HostedAccountOperation.Suspend => HostpanelErrorCodes.SERVICE_SUSPEND_UPSTREAM_FAILED,
            HostedAccountOperation.Unsuspend => HostpanelErrorCodes.SERVICE_UNSUSPEND_UPSTREAM_FAILED,
            _ => HostpanelErrorCodes.SERVICE_TERMINATE_UPSTREAM_FAILED,
        };
    }
}
