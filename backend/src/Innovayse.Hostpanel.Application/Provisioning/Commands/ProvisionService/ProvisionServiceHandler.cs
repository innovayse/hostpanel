using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Commands.ActivateCertificateService;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;
using Innovayse.Hostpanel.Application.Provisioning.Commands.RefreshServiceFromPanel;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Domain.Services.Events;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionService;

/// <summary>
/// Provisions a pending hosting service: selects a server, creates the account on its panel with
/// the service's stored hosting details, and activates the service on that server. The one place
/// an account is created, for the staff route and the client setup wizard alike.
/// </summary>
/// <remarks>
/// Safe to retry. The password is saved before the panel is called, so a retry sends the same
/// credentials the panel may already hold; a retry that meets the account an earlier attempt
/// created adopts it, sets the stored password on it and activates the service. The username and the
/// domain are what a client typed, so they never prove by themselves whose account it is: only an
/// account this service's own create may have made (<see cref="Domain.Services.ClientService.AccountCreateSent"/>)
/// is adopted. A username found in use before the create is refused with <c>PROVISIONING_USERNAME_TAKEN</c>, an account the create
/// itself meets with <c>PROVISIONING_ACCOUNT_CONFLICT</c>. The
/// billing period starts at the activation moment, not the order date.
/// </remarks>
public sealed class ProvisionServiceHandler
{
    /// <summary>The error codes that do not tell staff about a failed create: nothing to act on, a retry follows, or the client picks another username.</summary>
    private static readonly HashSet<string> NotAFailureForStaff = new(StringComparer.Ordinal)
    {
        HostpanelErrorCodes.SERVICE_NOT_FOUND,
        HostpanelErrorCodes.SERVICE_NOT_PENDING,
        HostpanelErrorCodes.PROVISIONING_PENDING,
        HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN,
        HostpanelErrorCodes.PROVISIONING_USERNAME_TAKEN,
        HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING,
        HostpanelErrorCodes.SERVICE_ONE_TIME_NOTHING_TO_MANAGE,
    };

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the service's product is read through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Lists the modules an order may be placed on and sends the create to the panel or the virtual server platform of the selected server.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Selects the optimal server using the proportional-fill strategy.</summary>
    private readonly IServerSelector _serverSelector;

    /// <summary>Logs a provider failure without putting its detail on the wire.</summary>
    private readonly ILogger<ProvisionServiceHandler> _logger;

    /// <summary>Reads the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Keeps a second create of the same service from running while one is in flight.</summary>
    private readonly ServiceLifecycleGuard _lifecycle;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">The bus the service's product is read through.</param>
    /// <param name="router">Lists the modules an order may be placed on and sends the create to the panel or the virtual server platform of the selected server.</param>
    /// <param name="serverSelector">Selects the optimal server using the proportional-fill strategy.</param>
    /// <param name="logger">Logs a provider failure without putting its detail on the wire.</param>
    /// <param name="clock">Reads the current moment.</param>
    /// <param name="lifecycle">Keeps a second create of the same service from running while one is in flight.</param>
    public ProvisionServiceHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        ServiceProvisioningRouter router,
        IServerSelector serverSelector,
        ILogger<ProvisionServiceHandler> logger,
        IClock clock,
        ServiceLifecycleGuard lifecycle)
    {
        _context = context;
        _bus = bus;
        _router = router;
        _serverSelector = serverSelector;
        _logger = logger;
        _clock = clock;
        _lifecycle = lifecycle;
    }

    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="cmd">The service to provision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the id names no service, <c>SERVICE_NOT_PENDING</c>
    /// when the service is not Pending, <c>SERVICE_HOSTING_DETAILS_MISSING</c> when it has no
    /// domain or username yet, <c>PRODUCT_PACKAGE_MISSING</c> when its product names no hosting
    /// package, <c>PRODUCT_SERVER_GROUP_REQUIRED</c> when the product has no server group and servers
    /// run more than one supported panel, <c>NO_ELIGIBLE_SERVER</c> when no server has room, <c>PANEL_USERNAME_INVALID</c>
    /// or <c>PANEL_DOMAIN_INVALID</c> when the panel would never accept the stored username or domain, <c>PROVISIONING_USERNAME_TAKEN</c>
    /// when the username is already in use on the server and another one is needed, <c>PROVISIONING_ACCOUNT_CONFLICT</c>
    /// when the create met an account under the username that is not this service's, or
    /// <c>PROVISIONING_UPSTREAM_FAILED</c> when the provider rejects the request or answers a
    /// success without an account reference, or <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the
    /// provider could not tell whether the account was created and the call is to be retried, <c>PROVISIONING_PENDING</c>
    /// when the panel accepted the account and is still creating it, or the panel's own refusal code
    /// (<see cref="PanelErrorCodes"/>) when a panel plugin refused with a reason, or <c>SERVICE_LIFECYCLE_ALREADY_RUNNING</c> when
    /// another create (or other lifecycle call) of the service is in flight and this one was not started.
    /// </returns>
    /// <remarks>
    /// A failure that needs staff raises <see cref="ServiceProvisioningFailedEvent"/>; one that names no service, finds it
    /// already past Pending, is to be retried (still creating, outcome unknown) or needs only another username raises nothing.
    /// </remarks>
    public async Task<Result> HandleAsync(ProvisionServiceCommand cmd, CancellationToken ct)
    {
        var result = await DispatchAsync(cmd, ct);
        if (result.IsFailure && result.ErrorCode is { } code && !NotAFailureForStaff.Contains(code))
        {
            await RaiseFailedAsync(cmd.ServiceId, code, ct);
        }

        return result;
    }

    /// <summary>Raises <see cref="ServiceProvisioningFailedEvent"/> for a service that exists.</summary>
    /// <param name="serviceId">The service.</param>
    /// <param name="errorCode">The failure's error code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the event is handed to the bus.</returns>
    private async Task RaiseFailedAsync(int serviceId, string errorCode, CancellationToken ct)
    {
        var clientId = await _context.ClientServices.AsNoTracking()
            .Where(s => s.Id == serviceId)
            .Select(s => (int?)s.ClientId)
            .FirstOrDefaultAsync(ct);
        if (clientId is null)
        {
            return;
        }

        await _bus.PublishAsync(new ServiceProvisioningFailedEvent(serviceId, clientId.Value, errorCode) { OccurredAt = _clock.UtcNow });
    }

    /// <summary>
    /// Sends a licence service to its own use case, which guards itself, and runs every other create under
    /// <see cref="ServiceLifecycleGuard"/>, so two creates of one service never reach a provider at the same moment.
    /// </summary>
    /// <param name="cmd">The service to provision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; see <see cref="HandleAsync"/>.</returns>
    private async Task<Result> DispatchAsync(ProvisionServiceCommand cmd, CancellationToken ct)
    {
        // Read without tracking: the guarded create must load the service only once it holds the guard, to see what an earlier create did.
        var ordered = await _context.ClientServices.AsNoTracking()
            .Where(s => s.Id == cmd.ServiceId)
            .Select(s => new { s.ProductId, s.IsOneTime })
            .FirstOrDefaultAsync(ct);
        if (ordered is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        // Nothing is created for a purchase made once, whoever asks; its plugin delivers it.
        if (ordered.IsOneTime)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_ONE_TIME_NOTHING_TO_MANAGE);
        }

        // A licence is bought from a vendor, not created on a panel: it has its own use case and none of the hosting details.
        var typed = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(
            new GetProductsByIdsQuery([ordered.ProductId]), ct);
        if (typed.Value?.FirstOrDefault()?.Type is ProductType.Licence)
        {
            return await _bus.InvokeAsync<Result>(new ProvisionLicenceCommand(cmd.ServiceId), ct);
        }

        return await _lifecycle.RunAsync(
            cmd.ServiceId,
            () => ProvisionAsync(cmd, ct),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING),
            ct);
    }

    /// <summary>Provisions the service under the lifecycle guard; see <see cref="HandleAsync"/> for the outcomes.</summary>
    /// <param name="cmd">The service to provision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private async Task<Result> ProvisionAsync(ProvisionServiceCommand cmd, CancellationToken ct)
    {
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (service.Status is not ServiceStatus.Pending)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_PENDING);
        }

        // The product belongs to the Products module, so its type, package and server group are asked through its query.
        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(
            new GetProductsByIdsQuery([service.ProductId]), ct);
        var product = products.Value?.FirstOrDefault();

        // A certificate has no hosting account: it is activated on an authority account and ordered once the client sends a CSR.
        if (product is { Type: ProductType.Ssl })
        {
            // The Certificates module records the certificate and names its account; the service is this module's to activate.
            var activation = await _bus.InvokeAsync<Result<CertificateActivationDto>>(
                new ActivateCertificateServiceCommand(service.Id, product.PackageName, product.ServerGroupId, product.CertificateServerId), ct);
            if (activation.IsFailure)
            {
                return Result.FailureCode(activation.ErrorCode!);
            }

            var activatedAt = _clock.UtcNow;
            service.ActivateOn(activation.Value!.ServerId, activation.Value.ServiceReference, activatedAt, activatedAt);
            await _context.SaveChangesAsync(ct);
            return Result.Success();
        }

        // A real panel account is created from these, so a made-up name is never sent in their place.
        if (string.IsNullOrWhiteSpace(service.Domain) || string.IsNullOrWhiteSpace(service.Username))
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_HOSTING_DETAILS_MISSING);
        }

        if (product is null || string.IsNullOrWhiteSpace(product.PackageName))
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_PACKAGE_MISSING);
        }

        // An earlier attempt pinned its server: the account or virtual server it may have created lives there, so the retry goes back
        // to it and never selects another server, where a second one would be created. Otherwise only a server whose panel the
        // factory can drive is ever chosen, in a group or not: any other would only fail the order at the panel.
        ServerConnectionDto? server;
        if (service.ServerId is { } pinnedId)
        {
            server = await _bus.FindServerAsync(pinnedId, ct);
        }
        else if (product.ServerGroupId is { } groupId)
        {
            server = await _serverSelector.SelectFromGroupAsync(groupId, await _router.SupportedModulesAsync(ct), ct);
        }
        else
        {
            // A package names a plan on one panel, so with no group the panel must be unambiguous:
            // servers on one supported panel decide it; servers on several leave it to staff.
            var inUse = await _serverSelector.ModulesInUseAsync(await _router.SupportedModulesAsync(ct), ct);
            if (inUse.Count > 1)
            {
                return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SERVER_GROUP_REQUIRED);
            }

            server = await _serverSelector.SelectAsync(inUse, ct);
        }

        if (server is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
        }

        // A platform that creates servers only with an SSH key never gets a create without one, and nothing is stored or sent before this
        // is settled: the order and the admin create refuse such a service earlier, so a pending one that reaches here lost its key.
        if (_router.RequiresSshKey(server) && string.IsNullOrWhiteSpace(service.SshPublicKey))
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED);
        }

        // A staff-provisioned service may have no password yet; the generated one is stored with
        // the other details so the account's credentials are never known to the panel alone.
        var password = string.IsNullOrEmpty(service.Password) ? HostingPasswordGenerator.Generate() : service.Password;
        service.AssignHostingAccount(service.Domain, service.Username, password);
        service.PinServer(server.Id);

        // A virtual server platform finds an earlier attempt by the service itself, never by a name the client chose.
        var isPanel = !_router.IsVirtualServer(server);
        var mayAdopt = service.AccountCreateSent;
        if (isPanel)
        {
            var free = await RequireFreeUsernameAsync(service, server, mayAdopt, ct);
            if (free.IsFailure)
            {
                return free;
            }
        }

        // Saved before the panel is called: if the answer is lost after the panel created the
        // account, the retry must send the password the account was created with, to the same server.
        await _context.SaveChangesAsync(ct);

        // The owner contact a panel keeps comes from the Clients module, through its brief query.
        var client = await _bus.GetRequiredClientBriefAsync(service.ClientId, withEmail: true, ct);
        var order = new ProvisionAccountOrder(
            service.Id, service.Domain, service.Username, password, product.PackageName,
            client.Id, client.Email, $"{client.FirstName} {client.LastName}".Trim())
        {
            SshPublicKey = service.SshPublicKey,
            ProductOptions = product.ToOrderOptions(),
            AsReseller = product.ProvisionAsReseller,
        };

        // The panel's own refusals (an invalid username or domain among them, which staff can fix in the stored value) pass
        // through as the panel family; PROVISIONING_OUTCOME_UNKNOWN is a create that may or may not have happened, which is not a refusal: the service
        // stays Pending with its saved password and the retry adopts the account if the first attempt made it.
        // From here on a caller that leaves cancels nothing: a closed browser tab must not cut a create short or lose its answer. The
        // provider's own time limit bounds the wait.
        ct = CancellationToken.None;
        var call = await PanelCall.RunAsync(
            () => _router.ProvisionAsync(server, order, product.ImageId, service.LocationId, ct),
            _logger, "Provisioning", service.Id, server.Id, ct, HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED,
            HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED,
            HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
        if (call.IsFailure)
        {
            if (call.ErrorCode != HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN && !mayAdopt)
            {
                await RecordCreateSentAsync(service, false, ct);
            }

            return Result.FailureCode(call.ErrorCode!);
        }

        var result = call.Value!;
        if (result.Outcome is ProvisioningOutcome.Refused)
        {
            if (!mayAdopt)
            {
                await RecordCreateSentAsync(service, false, ct);
            }

            _logger.LogWarning(
                "Provisioning service {ServiceId} on server {ServerId} was refused: {ErrorMessage}",
                service.Id, server.Id, result.ErrorMessage);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED);
        }

        if (result.Outcome is ProvisioningOutcome.Pending)
        {
            // The panel is still creating the account. Nothing is activated: the service keeps its saved details and stays
            // Pending, and the retry finds the account (the panel answers AlreadyApplied once it is ready) and adopts it.
            await RecordCreateSentAsync(service, true, ct);
            _logger.LogInformation(
                "Provisioning service {ServiceId} on server {ServerId} is pending on the panel.", service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_PENDING);
        }

        if (result.Outcome is ProvisioningOutcome.AlreadyExists
            && ((isPanel && !mayAdopt)
                || !string.Equals(result.ExistingAccountDomain, service.Domain, StringComparison.OrdinalIgnoreCase)))
        {
            // Somebody else's account holds the username: adopting it would hand this client a
            // stranger's hosting, so the service stays Pending for staff to resolve. A first create that meets an
            // account did not make it, whatever domain it reports.
            await RecordCreateSentAsync(service, false, ct);
            _logger.LogError(
                "Provisioning service {ServiceId} on server {ServerId} met an existing account that is not the service's; staff attention needed.",
                service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);
        }

        if (string.IsNullOrWhiteSpace(result.ProvisioningRef))
        {
            // Without a reference no later suspend, unsuspend or terminate could find the account.
            _logger.LogWarning(
                "Provisioning service {ServiceId} on server {ServerId} answered {Outcome} without an account reference.",
                service.Id, server.Id, result.Outcome);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED);
        }

        if (isPanel && result.Outcome is ProvisioningOutcome.AlreadyExists)
        {
            var synced = await SetAdoptedPasswordAsync(service, server, result.ProvisioningRef, password, ct);
            if (synced.IsFailure)
            {
                return synced;
            }
        }

        // A platform that gives root no password at all (the server is reached only with the SSH key of the create) leaves nothing to
        // keep: the password saved before the call is dropped, and none is stored for the service from here on.
        if (result.SshKeyOnly)
        {
            service.MarkSshKeyOnly();
        }

        // A platform that cannot set the password it was sent (a virtual server platform that generates the root password) answers the
        // one it set: the service must hold that one, or the client is handed a password that does not work.
        else if (!string.IsNullOrEmpty(result.AssignedPassword))
        {
            service.AssignHostingAccount(service.Domain, service.Username, result.AssignedPassword);
        }

        // Record the server alongside the activation: the suspend, unsuspend, terminate and
        // single-sign-on handlers all give up when ServerId is null, so a service activated
        // without one could never be acted on again. The billing period is anchored on the
        // activation moment, so the client pays from when the account exists.
        var now = _clock.UtcNow;
        service.ActivateOn(server.Id, result.ProvisioningRef, now, now);

        await _context.SaveChangesAsync(ct);

        await RefreshAssignedIpAsync(service.Id, ct);
        return Result.Success();
    }

    /// <summary>
    /// Refuses a create under a username that is already somebody's: one of another live service on the same server, or, on a first
    /// create, one the panel says it holds. A retry is held to the first rule too: another service may have got the name since the
    /// lost answer, and the account the retry finds is then that one's. Once the panel says the name is free the create is recorded
    /// as sent, before it goes out, so an account a lost answer hides can be told from a stranger's. A panel that cannot tell
    /// records nothing: its create still runs, and an account a retry then finds is left to staff.
    /// </summary>
    /// <param name="service">The tracked service; the caller saves it before the create.</param>
    /// <param name="server">The server the account is to be created on.</param>
    /// <param name="mayAdopt">Whether an earlier create of the service may have made the account, so the panel holding it is no conflict.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>PROVISIONING_USERNAME_TAKEN</c>.</returns>
    private async Task<Result> RequireFreeUsernameAsync(
        ClientService service, ServerConnectionDto server, bool mayAdopt, CancellationToken ct)
    {
        var username = service.Username!;
        var usernameLower = username.ToLower();
        var taken = await _context.ClientServices.AnyAsync(
            s => s.Id != service.Id
                && s.ServerId == server.Id
                && s.Status != ServiceStatus.Terminated
                && s.Username != null && s.Username.ToLower() == usernameLower,
            ct);
        if (!taken && mayAdopt)
        {
            return Result.Success();
        }

        var held = taken ? true : await _router.HoldsAccountAsync(server, new AccountStateOrder(service.Id, username), ct);
        if (held is true)
        {
            _logger.LogWarning(
                "Provisioning service {ServiceId} on server {ServerId} was refused: the username is already in use there.",
                service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_USERNAME_TAKEN);
        }

        service.RecordAccountCreateSent(held is false);
        return Result.Success();
    }

    /// <summary>Records and saves whether a create of the service may have made its account.</summary>
    /// <param name="service">The tracked service.</param>
    /// <param name="sent">Whether one may have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once it is saved.</returns>
    private async Task RecordCreateSentAsync(ClientService service, bool sent, CancellationToken ct)
    {
        service.RecordAccountCreateSent(sent);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Sets the stored password on an adopted account: the client may have typed another one on the retry than the account was
    /// created with, and the service must hold the one that opens it. A panel that cannot change a password keeps the account usable
    /// through its sign in link, so that alone does not stop the activation.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="server">The server the account lives on.</param>
    /// <param name="provisioningRef">The panel's reference of the account.</param>
    /// <param name="password">The password the service holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, the panel's own refusal code, or <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the panel did not answer and the call is to be retried.</returns>
    private async Task<Result> SetAdoptedPasswordAsync(
        ClientService service, ServerConnectionDto server, string provisioningRef, string password, CancellationToken ct)
    {
        var outcome = await PanelCall.RunAsync(
            () => _router.SetPanelPasswordAsync(server, new ChangeAccountPasswordOrder(service.Id, provisioningRef, password), ct),
            _logger, "Setting the password of an adopted account", service.Id, server.Id, ct, HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN);
        return outcome.ErrorCode == HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED ? Result.Success() : outcome;
    }

    /// <summary>
    /// Reads the account just created back from its panel so the service shows the IP address it is served on. The service is already
    /// active and saved, so a panel that cannot say (a provider that cannot read one account, a refusal, an outage) is logged and
    /// leaves the provisioning a success: the address can be refreshed later from the service.
    /// </summary>
    /// <param name="serviceId">The service that was just activated.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the panel was asked.</returns>
    private async Task RefreshAssignedIpAsync(int serviceId, CancellationToken ct)
    {
        try
        {
            var refreshed = await _bus.InvokeAsync<Result>(new RefreshServiceFromPanelCommand(serviceId), ct);
            if (refreshed.IsFailure)
            {
                _logger.LogInformation(
                    "Service {ServiceId} was provisioned but its account could not be read back from the panel: {ErrorCode}.",
                    serviceId, refreshed.ErrorCode);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nothing the read-back does may undo a provisioning that already succeeded and was saved.
            _logger.LogWarning(ex, "Service {ServiceId} was provisioned but reading its account back from the panel failed.", serviceId);
        }
    }
}
