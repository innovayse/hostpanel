using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// No-op provisioning provider the factory returns when <see cref="Settings.ProvisioningOptions.UseFakeProvider"/> is on, in
/// development and testing only. Returns predictable results without calling any control panel, so the setup flow completes
/// against seeded data.
/// </summary>
public sealed class DevelopmentProvisioningProvider : IProvisioningProvider
{
    /// <summary>The address the stand-in panel claims to live at; reserved for documentation.</summary>
    private const string PanelUrl = "https://panel.dev.example.com";

    /// <summary>Logger instance.</summary>
    private readonly ILogger<DevelopmentProvisioningProvider> _logger;

    /// <summary>Initializes a new instance of the <see cref="DevelopmentProvisioningProvider"/> class.</summary>
    /// <param name="logger">Logger instance.</param>
    public DevelopmentProvisioningProvider(ILogger<DevelopmentProvisioningProvider> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<ProvisioningResult> ProvisionAsync(ProvisionAccountOrder req, CancellationToken ct)
    {
        var provRef = $"dev-{req.Username}@{req.DomainName}";
        _logger.LogInformation(
            "Development provider: provisioned service {ServiceId} → domain={Domain} user={Username} ref={Ref}",
            req.ServiceId, req.DomainName, req.Username, provRef);
        return Task.FromResult(ProvisioningResult.Created(provRef));
    }

    /// <inheritdoc/>
    public Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: suspend ref={Ref}", req.ProvisioningRef);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: unsuspend ref={Ref}", req.ProvisioningRef);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task TerminateAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: terminate ref={Ref}", req.ProvisioningRef);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<ServiceCredentials> GetCredentialsAsync(AccountCredentialsOrder req, CancellationToken ct)
    {
        var creds = new ServiceCredentials("devuser", "devpass", "dev.example.com", "127.0.0.1", PanelUrl);
        return Task.FromResult(creds);
    }

    /// <inheritdoc/>
    public Task<string> GetPanelSsoUrlAsync(PanelSsoOrder req, CancellationToken ct)
    {
        return Task.FromResult($"{PanelUrl}/sso?ref={Uri.EscapeDataString(req.ProvisioningRef)}");
    }

    /// <inheritdoc/>
    public Task ChangePasswordAsync(ChangeAccountPasswordOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: change password ref={Ref}", req.ProvisioningRef);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ChangePackageAsync(ChangeAccountPackageOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: change package ref={Ref} → {Package}", req.ProvisioningRef, req.NewPackage);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ReinstallAsync(ReinstallAccountOrder req, CancellationToken ct)
    {
        _logger.LogInformation("Development provider: reinstall ref={Ref}", req.ProvisioningRef);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">Always thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c>: the stand-in keeps no accounts to read.</exception>
    public Task<HostedAccountState> GetAccountAsync(AccountStateOrder req, CancellationToken ct)
    {
        throw new DomainRuleException(
            HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The development provider does not read a single account.");
    }

    /// <inheritdoc/>
    public Task<bool?> HoldsAccountAsync(AccountStateOrder req, CancellationToken ct) => Task.FromResult<bool?>(false);

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">Always thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c>: the stand-in has no packages to list.</exception>
    public Task<IReadOnlyList<string>> ListPackagesAsync(CancellationToken ct)
    {
        throw new DomainRuleException(
            HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The development provider does not list packages.");
    }
}
