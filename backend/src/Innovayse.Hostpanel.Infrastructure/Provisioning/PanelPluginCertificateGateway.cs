using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Extensions;
using Microsoft.Extensions.Logging;
using HostCoverage = Innovayse.Hostpanel.Domain.Certificates.Enums.CertificateCoverage;
using HostDcvMethod = Innovayse.Hostpanel.Domain.Certificates.Enums.CertificateDcvMethod;
using HostLevel = Innovayse.Hostpanel.Domain.Certificates.Enums.CertificateValidationLevel;
using HostOrganization = Innovayse.Hostpanel.Domain.Certificates.CertificateOrganization;
using HostStatus = Innovayse.Hostpanel.Domain.Certificates.Enums.CertificateOrderStatus;
using HostStep = Innovayse.Hostpanel.Domain.Certificates.CertificateValidationStep;
using HostStepStatus = Innovayse.Hostpanel.Domain.Certificates.Enums.CertificateValidationStepStatus;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// <see cref="ICertificateGateway"/> backed by an installed certificate plugin. Each call is one contract call through
/// <see cref="PanelPluginCaller"/>; the answer is mapped onto host types, and every refusal becomes a
/// <see cref="DomainRuleException"/> with a <c>PANEL_</c> code (<see cref="PanelOutcomeExtensions"/>). A call the plugin could not
/// finish throws what the caller throws, which the use cases treat as an unknown outcome and retry under the same reference.
/// Nothing the plugin says, no CSR, no approver and no organization is logged.
/// </summary>
public sealed class PanelPluginCertificateGateway : ICertificateGateway
{
    /// <summary>The plugin that serves the server's module.</summary>
    private readonly string _pluginId;

    /// <summary>The authority account every call is made for.</summary>
    private readonly ServerConnectionDto _server;

    /// <summary>Activates the plugin and runs one call on it.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection the plugin receives, reading the server's stored secret.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives the plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Records an order the authority has not named yet.</summary>
    private readonly ILogger<PanelPluginCertificateGateway> _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelPluginCertificateGateway"/> class.</summary>
    /// <param name="pluginId">The plugin that serves the server's module.</param>
    /// <param name="server">The authority account every call is made for.</param>
    /// <param name="caller">Activates the plugin and runs one call on it.</param>
    /// <param name="connections">Builds the connection the plugin receives.</param>
    /// <param name="references">Gives the plugin the opaque reference it sees for a client.</param>
    /// <param name="logger">Records an order the authority has not named yet.</param>
    public PanelPluginCertificateGateway(
        string pluginId,
        ServerConnectionDto server,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        ILogger<PanelPluginCertificateGateway> logger)
    {
        _pluginId = pluginId;
        _server = server;
        _caller = caller;
        _connections = connections;
        _references = references;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CertificateProductDto>> ListProductsAsync(CancellationToken ct)
    {
        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.ListProductsAsync),
            (plugin, server, token) => plugin.ListProductsAsync(new CertificateCatalogContext(server), token),
            ct);
        result.Outcome.EnsureDone(result.Reason);

        return (result.Value ?? [])
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Id))
            .DistinctBy(p => p.Id, StringComparer.Ordinal)
            .Select(p => new CertificateProductDto(
                p.Id,
                string.IsNullOrWhiteSpace(p.Name) ? p.Id : p.Name,
                ToHost(p.ValidationLevel),
                ToHost(p.Coverage),
                Math.Max(0, p.MaxSans),
                (p.TermsMonths ?? []).Where(term => term > 0).Distinct().Order().ToList(),
                p.Cost is >= 0 && p.Currency is not null ? p.Cost : null,
                p.Cost is >= 0 && p.Currency is not null ? p.Currency : null))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<CertificateOrderStateDto?> OrderAsync(CertificateOrderRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.OrderAsync),
            (plugin, server, token) => plugin.OrderAsync(ToContext(req, server), token),
            ct);
        return Placed(result, req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<CertificateOrderStateDto?> FindOrderAsync(string serviceReference, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceReference);

        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.FindOrderAsync),
            (plugin, server, token) => plugin.FindOrderAsync(new CertificateFindContext(server, serviceReference), token),
            ct);

        // No order under the reference: the order call decides, and it is idempotent on the same reference.
        if (result.Outcome is PanelOperationOutcome.NotFound or PanelOperationOutcome.NotSupported)
        {
            return null;
        }

        result.Outcome.EnsureDone(result.Reason);
        return result.Value is { } value ? ToHost(value) : null;
    }

    /// <inheritdoc/>
    public async Task<CertificateOrderStateDto> GetStatusAsync(int serviceId, string provisioningRef, CancellationToken ct)
    {
        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.GetStatusAsync),
            (plugin, server, token) => plugin.GetStatusAsync(new PanelAccountContext(server, new PanelService(serviceId, provisioningRef)), token),
            ct);
        return Required(result);
    }

    /// <inheritdoc/>
    public async Task<IssuedCertificateDto> DownloadAsync(int serviceId, string provisioningRef, CancellationToken ct)
    {
        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.DownloadAsync),
            (plugin, server, token) => plugin.DownloadAsync(new PanelAccountContext(server, new PanelService(serviceId, provisioningRef)), token),
            ct);
        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } issued)
        {
            throw new DomainRuleException(HostpanelErrorCodes.PANEL_NOT_ISSUED_YET, "The certificate plugin answered no certificate.");
        }

        return new IssuedCertificateDto(issued.CertificatePem, issued.ChainPem ?? string.Empty, issued.SerialNumber, issued.NotBefore, issued.NotAfter);
    }

    /// <inheritdoc/>
    public async Task<CertificateOrderStateDto> ReissueAsync(CertificateReissueRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.ReissueAsync),
            (plugin, server, token) => plugin.ReissueAsync(
                new CertificateReissueContext(
                    server, new PanelService(req.ServiceId, req.ProvisioningRef), req.CsrPem, req.CommonName, req.Sans,
                    ToSdk(req.DcvMethod, req.ApproverEmail, req.ApproverEmails)),
                token),
            ct);
        return Required(result);
    }

    /// <inheritdoc/>
    public async Task<CertificateOrderStateDto?> RenewAsync(CertificateOrderRequest req, string previousProvisioningRef, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);
        ArgumentException.ThrowIfNullOrWhiteSpace(previousProvisioningRef);

        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.RenewAsync),
            (plugin, server, token) => plugin.RenewAsync(new CertificateRenewContext(ToContext(req, server), previousProvisioningRef), token),
            ct);
        return Placed(result, req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task CancelAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct)
    {
        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.CancelAsync),
            (plugin, server, token) => plugin.CancelAsync(new CertificateActionContext(server, new PanelService(serviceId, provisioningRef), reason), token),
            ct);

        // An order the authority does not hold is not there to cancel, which is what was asked.
        if (result.Outcome is PanelOperationOutcome.NotFound)
        {
            return;
        }

        result.Outcome.EnsureDone(result.Reason);
    }

    /// <inheritdoc/>
    public async Task RevokeAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct)
    {
        var result = await RunAsync(
            nameof(IProvisioningCertificatePlugin.RevokeAsync),
            (plugin, server, token) => plugin.RevokeAsync(new CertificateActionContext(server, new PanelService(serviceId, provisioningRef), reason), token),
            ct);
        result.Outcome.EnsureDone(result.Reason);
    }

    /// <summary>Maps the answer of an order or a renewal: the order, or <see langword="null"/> when the authority has not named it yet.</summary>
    /// <param name="result">What the plugin answered.</param>
    /// <param name="serviceId">The service, for the log.</param>
    /// <returns>The order, or <see langword="null"/>.</returns>
    /// <exception cref="DomainRuleException">The plugin refused, does not support it, or answered no order.</exception>
    private CertificateOrderStateDto? Placed(ValueResult<CertificateOrderState, PanelRefusalReason> result, int serviceId)
    {
        if (result.Outcome is PanelOperationOutcome.Pending && result.Value is null)
        {
            _logger.LogInformation("The certificate order of service {ServiceId} was accepted and is not named yet.", serviceId);
            return null;
        }

        return Required(result);
    }

    /// <summary>Maps an answer that must carry an order.</summary>
    /// <param name="result">What the plugin answered.</param>
    /// <returns>The order.</returns>
    /// <exception cref="DomainRuleException">The plugin refused, did not find it, does not support it, or answered no usable order.</exception>
    private static CertificateOrderStateDto Required(ValueResult<CertificateOrderState, PanelRefusalReason> result)
    {
        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } value || string.IsNullOrWhiteSpace(value.ProvisioningRef))
        {
            throw new DomainRuleException(HostpanelErrorCodes.PANEL_REFUSED, "The certificate plugin answered no order the host can use.");
        }

        return ToHost(value);
    }

    /// <summary>Builds the SDK context of an order.</summary>
    /// <param name="req">The host's order.</param>
    /// <param name="server">The connection.</param>
    /// <returns>The context.</returns>
    private CertificateOrderContext ToContext(CertificateOrderRequest req, PanelServerConnection server)
    {
        return new CertificateOrderContext(
            server,
            new PanelService(req.ServiceId, null),
            req.ServiceReference,
            new PanelClientRef(_references.ForClient(_pluginId, req.ClientId), req.ClientEmail, req.ClientName),
            req.ProductCode,
            req.TermMonths,
            req.CsrPem,
            req.CommonName,
            req.Sans,
            ToSdk(req.DcvMethod, req.ApproverEmail, req.ApproverEmails),
            req.Organization is { } org ? ToSdk(org) : null);
    }

    /// <summary>Runs one call on the plugin. The stored secret is read only once the plugin is resolved and available.</summary>
    /// <typeparam name="TResult">What the call answers.</typeparam>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="call">The call on the activated plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the plugin answered.</returns>
    private Task<TResult> RunAsync<TResult>(
        string operation, Func<IProvisioningCertificatePlugin, PanelServerConnection, CancellationToken, Task<TResult>> call, CancellationToken ct)
    {
        return _caller.RunAsync<IProvisioningCertificatePlugin, TResult>(
            _pluginId, operation, async (plugin, token) => await call(plugin, await _connections.ReadAsync(_server, token), token), ct);
    }

    /// <summary>Maps an order state.</summary>
    /// <param name="state">The plugin's state.</param>
    /// <returns>The host's state.</returns>
    private static CertificateOrderStateDto ToHost(CertificateOrderState state)
    {
        return new CertificateOrderStateDto(
            state.ProvisioningRef,
            ToHost(state.Status),
            (state.ValidationSteps ?? []).Where(step => step is not null).Select(step => ToHost(step)).ToList(),
            state.NotAfter);
    }

    /// <summary>Maps a validation step.</summary>
    /// <param name="step">The plugin's step.</param>
    /// <returns>The host's step.</returns>
    private static HostStep ToHost(CertificateValidationStep step)
    {
        return new HostStep(
            step.Name,
            step.Method is { } method ? ToHost(method) : null,
            step.Status switch
            {
                CertificateValidationStepStatus.Passed => HostStepStatus.Passed,
                CertificateValidationStepStatus.Failed => HostStepStatus.Failed,
                _ => HostStepStatus.Pending,
            },
            step.ApproverEmail,
            step.HttpUrl,
            step.HttpContent,
            step.CnameHost,
            step.CnameTarget,
            step.TxtRecordName,
            step.TxtRecordValue);
    }

    /// <summary>Maps an order status. A value the host does not know is refused, so it is never read as issued.</summary>
    /// <param name="status">The plugin's status.</param>
    /// <returns>The host's status.</returns>
    /// <exception cref="DomainRuleException">The status is not one the host knows.</exception>
    private static HostStatus ToHost(CertificateStatus status) => status switch
    {
        CertificateStatus.Pending => HostStatus.Pending,
        CertificateStatus.Validating => HostStatus.Validating,
        CertificateStatus.Issued => HostStatus.Issued,
        CertificateStatus.Rejected => HostStatus.Rejected,
        CertificateStatus.Revoked => HostStatus.Revoked,
        CertificateStatus.Expired => HostStatus.Expired,
        CertificateStatus.Cancelled => HostStatus.Cancelled,
        _ => throw new DomainRuleException(HostpanelErrorCodes.PANEL_REFUSED, "The certificate plugin answered a status the host does not know."),
    };

    /// <summary>Maps a validation level; an unknown one is treated as the strictest, so an organization is asked for.</summary>
    /// <param name="level">The plugin's level.</param>
    /// <returns>The host's level.</returns>
    private static HostLevel ToHost(CertificateValidationLevel level) => level switch
    {
        CertificateValidationLevel.Domain => HostLevel.Domain,
        CertificateValidationLevel.Organization => HostLevel.Organization,
        _ => HostLevel.Extended,
    };

    /// <summary>Maps a coverage; an unknown one is treated as a single name.</summary>
    /// <param name="coverage">The plugin's coverage.</param>
    /// <returns>The host's coverage.</returns>
    private static HostCoverage ToHost(CertificateCoverage coverage) => coverage switch
    {
        CertificateCoverage.MultiDomain => HostCoverage.MultiDomain,
        CertificateCoverage.Wildcard => HostCoverage.Wildcard,
        _ => HostCoverage.Single,
    };

    /// <summary>Maps a validation method from the plugin.</summary>
    /// <param name="method">The plugin's method.</param>
    /// <returns>The host's method.</returns>
    private static HostDcvMethod ToHost(CertificateDcvMethod method) => method switch
    {
        CertificateDcvMethod.Http => HostDcvMethod.Http,
        CertificateDcvMethod.Cname => HostDcvMethod.Cname,
        CertificateDcvMethod.DnsTxt => HostDcvMethod.DnsTxt,
        _ => HostDcvMethod.Email,
    };

    /// <summary>Maps a validation method to the plugin.</summary>
    /// <param name="method">The host's method.</param>
    /// <returns>The plugin's method.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="method"/> is a value the host does not know.</exception>
    private static CertificateDcvMethod ToSdk(HostDcvMethod method) => method switch
    {
        HostDcvMethod.Email => CertificateDcvMethod.Email,
        HostDcvMethod.Http => CertificateDcvMethod.Http,
        HostDcvMethod.Cname => CertificateDcvMethod.Cname,
        HostDcvMethod.DnsTxt => CertificateDcvMethod.DnsTxt,
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown validation method."),
    };

    /// <summary>Maps a validation choice to the plugin: the method, the shared approver and, for e-mail validation, the approver per name.</summary>
    /// <param name="method">The host's method.</param>
    /// <param name="approverEmail">The approver for every name the map does not list.</param>
    /// <param name="approverEmails">The approver per name, or <see langword="null"/>.</param>
    /// <returns>The plugin's choice.</returns>
    private static CertificateDcvChoice ToSdk(HostDcvMethod method, string? approverEmail, IReadOnlyDictionary<string, string>? approverEmails)
    {
        return new CertificateDcvChoice(ToSdk(method), approverEmail)
        {
            ApproverEmails = method is HostDcvMethod.Email && approverEmails is { Count: > 0 } ? approverEmails : null,
        };
    }

    /// <summary>Maps an organization to the plugin.</summary>
    /// <param name="org">The host's organization.</param>
    /// <returns>The plugin's organization.</returns>
    private static CertificateOrganizationContact ToSdk(HostOrganization org)
    {
        return new CertificateOrganizationContact(
            org.OrganizationName, org.AddressLine, org.City, org.Region, org.PostalCode, org.CountryCode, org.Phone,
            org.ContactName, org.ContactEmail, org.ContactPhone)
        {
            GivenName = org.GivenName,
            FamilyName = org.FamilyName,
            OrganizationDivision = org.OrganizationDivision,
        };
    }
}
