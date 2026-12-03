using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// The certificate of a service as the client portal and the admin panel show it. It never holds the CSR, a key or the
/// organization's contact; the issued certificate itself is fetched separately.
/// </summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="Status">Where the certificate stands.</param>
/// <param name="ProductCode">The authority's product id.</param>
/// <param name="Product">The product as the authority lists it, or <see langword="null"/> when the authority could not be asked.</param>
/// <param name="TermMonths">The term in months.</param>
/// <param name="CommonName">The common name, once submitted.</param>
/// <param name="Sans">The names besides the common name.</param>
/// <param name="DcvMethod">The validation method, once submitted.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation.</param>
/// <param name="OrganizationName">The organization's name for an organization or extended validation order.</param>
/// <param name="ValidationSteps">The validation steps the authority last reported.</param>
/// <param name="HasCertificate">Whether an issued certificate is stored and can be downloaded.</param>
/// <param name="SerialNumber">The serial number of the issued certificate.</param>
/// <param name="NotBefore">The start of validity of the issued certificate.</param>
/// <param name="NotAfter">The end of validity of the issued certificate.</param>
/// <param name="FailureCode">The error code of the last refused submission, shown until the next one.</param>
/// <param name="SubmittedAt">When the current order was submitted.</param>
/// <param name="CheckedAt">When the authority was last asked.</param>
/// <param name="ProvisioningRef">The authority's reference; for staff only, <see langword="null"/> in the client portal.</param>
/// <param name="PreviousProvisioningRef">The reference of the order a running renewal renews; for staff only.</param>
public sealed record CertificateDetailsDto(
    int ServiceId,
    CertificateOrderStatus Status,
    string ProductCode,
    CertificateProductDto? Product,
    int TermMonths,
    string? CommonName,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod? DcvMethod,
    string? ApproverEmail,
    string? OrganizationName,
    IReadOnlyList<CertificateValidationStep> ValidationSteps,
    bool HasCertificate,
    string? SerialNumber,
    DateTimeOffset? NotBefore,
    DateTimeOffset? NotAfter,
    string? FailureCode,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? CheckedAt,
    string? ProvisioningRef,
    string? PreviousProvisioningRef)
{
    /// <summary>Gets whether staff may revoke the certificate: its authority's plugin declares revoke. Always <see langword="false"/> in the client portal.</summary>
    public bool CanRevoke { get; init; }

    /// <summary>Builds the view of a certificate.</summary>
    /// <param name="order">The certificate.</param>
    /// <param name="product">The product as the authority lists it, if known.</param>
    /// <param name="forStaff">Whether the authority's references are included.</param>
    /// <param name="canRevoke">Whether the authority's plugin declares revoke; only shown to staff.</param>
    /// <returns>The view.</returns>
    public static CertificateDetailsDto From(CertificateOrder order, CertificateProductDto? product, bool forStaff, bool canRevoke = false)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new CertificateDetailsDto(
            order.ServiceId,
            order.Status,
            order.ProductCode,
            product,
            order.TermMonths,
            order.CommonName,
            order.Sans,
            order.DcvMethod,
            order.ApproverEmail,
            order.Organization?.OrganizationName,
            order.ValidationSteps,
            order.HasCertificate,
            order.SerialNumber,
            order.NotBefore,
            order.NotAfter,
            order.FailureCode,
            order.SubmittedAt,
            order.CheckedAt,
            forStaff ? order.ProvisioningRef : null,
            forStaff ? order.PreviousProvisioningRef : null)
        {
            CanRevoke = forStaff && canRevoke,
        };
    }
}
