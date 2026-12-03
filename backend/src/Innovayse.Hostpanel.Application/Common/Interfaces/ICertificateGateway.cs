using Innovayse.Hostpanel.Application.Certificates.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// The operations of a certificate authority, for one authority account (a server). Implemented in Infrastructure on top of an
/// installed certificate plugin; every value is a host type. A refusal is a <see cref="Domain.DomainRuleException"/> with a
/// <c>PANEL_</c> code; a call whose outcome is unknown throws something else, and the caller treats it as unfinished.
/// </summary>
public interface ICertificateGateway
{
    /// <summary>Lists the products the account can order.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, each once.</returns>
    public Task<IReadOnlyList<CertificateProductDto>> ListProductsAsync(CancellationToken ct);

    /// <summary>Places an order, or finds the one placed under the same reference.</summary>
    /// <param name="req">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or <see langword="null"/> when the authority accepted it but has not named an order yet.</returns>
    public Task<CertificateOrderStateDto?> OrderAsync(CertificateOrderRequest req, CancellationToken ct);

    /// <summary>Finds the order placed under a host reference.</summary>
    /// <param name="serviceReference">The host's reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or <see langword="null"/> when none was placed under it.</returns>
    public Task<CertificateOrderStateDto?> FindOrderAsync(string serviceReference, CancellationToken ct);

    /// <summary>Reads where an order stands.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="provisioningRef">The authority's reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order.</returns>
    public Task<CertificateOrderStateDto> GetStatusAsync(int serviceId, string provisioningRef, CancellationToken ct);

    /// <summary>Downloads the issued certificate of an order.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="provisioningRef">The authority's reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The certificate.</returns>
    public Task<IssuedCertificateDto> DownloadAsync(int serviceId, string provisioningRef, CancellationToken ct);

    /// <summary>Reissues the certificate of an order with a new CSR.</summary>
    /// <param name="req">The reissue.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order after the reissue.</returns>
    public Task<CertificateOrderStateDto> ReissueAsync(CertificateReissueRequest req, CancellationToken ct);

    /// <summary>Renews an order as a new order linked to the old one, or finds the renewal placed under the same reference.</summary>
    /// <param name="req">The new order.</param>
    /// <param name="previousProvisioningRef">The authority's reference of the order it renews.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new order, or <see langword="null"/> when the authority has not named it yet.</returns>
    public Task<CertificateOrderStateDto?> RenewAsync(CertificateOrderRequest req, string previousProvisioningRef, CancellationToken ct);

    /// <summary>Cancels an order that is not issued. An order already cancelled, or one the authority does not hold, is a success.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="provisioningRef">The authority's reference.</param>
    /// <param name="reason">The host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is cancelled.</returns>
    public Task CancelAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct);

    /// <summary>Revokes an issued certificate. Irreversible. A certificate already revoked is a success.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="provisioningRef">The authority's reference.</param>
    /// <param name="reason">The host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is revoked.</returns>
    public Task RevokeAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct);
}
