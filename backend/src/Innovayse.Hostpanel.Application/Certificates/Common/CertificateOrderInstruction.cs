using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// An order (or a renewal) for the certificate gateway. <see cref="ServiceReference"/> is the idempotency key the host saved
/// before the call. The CSR, the approver address and the organization are never logged, so the printed form leaves them out.
/// </summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="ServiceReference">The host's reference of the order.</param>
/// <param name="ClientId">The client, for the plugin's opaque client reference.</param>
/// <param name="ClientEmail">The client's e-mail address, when known.</param>
/// <param name="ClientName">The client's name, when known.</param>
/// <param name="ProductCode">The authority's product id.</param>
/// <param name="TermMonths">The term in months.</param>
/// <param name="CsrPem">The CSR in PEM form.</param>
/// <param name="CommonName">The common name, lower case.</param>
/// <param name="Sans">The names besides the common name.</param>
/// <param name="DcvMethod">The validation method.</param>
/// <param name="ApproverEmail">The approver address for e-mail validation.</param>
/// <param name="Organization">The organization for an organization or extended validation product.</param>
/// <param name="ApproverEmails">The approver address per name (the common name or a SAN) for e-mail validation; a name it does not list uses <paramref name="ApproverEmail"/>.</param>
public sealed record CertificateOrderInstruction(
    int ServiceId,
    string ServiceReference,
    int ClientId,
    string? ClientEmail,
    string? ClientName,
    string ProductCode,
    int TermMonths,
    string CsrPem,
    string CommonName,
    IReadOnlyList<string> Sans,
    CertificateDcvMethod DcvMethod,
    string? ApproverEmail,
    CertificateOrganization? Organization,
    IReadOnlyDictionary<string, string>? ApproverEmails = null)
{
    /// <summary>Prints the instruction without the CSR, the client's contact, the approver and the organization.</summary>
    /// <returns>The printed form.</returns>
    public override string ToString() =>
        $"{nameof(CertificateOrderInstruction)} {{ {nameof(ServiceId)} = {ServiceId}, {nameof(ProductCode)} = {ProductCode}, {nameof(TermMonths)} = {TermMonths} }}";

    /// <summary>Builds the request for a certificate's current order from what it holds.</summary>
    /// <param name="order">The certificate, with a submitted request.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="clientEmail">The client's e-mail address.</param>
    /// <param name="clientName">The client's name.</param>
    /// <returns>The request.</returns>
    /// <exception cref="InvalidOperationException">The certificate holds no request yet.</exception>
    public static CertificateOrderInstruction For(CertificateOrder order, int clientId, string? clientEmail, string? clientName)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (order.CsrPem is null || order.CommonName is null || order.DcvMethod is null)
        {
            throw new InvalidOperationException("The certificate holds no submitted request.");
        }

        return new CertificateOrderInstruction(
            order.ServiceId,
            order.ServiceReference,
            clientId,
            clientEmail,
            clientName,
            order.ProductCode,
            order.TermMonths,
            order.CsrPem,
            order.CommonName,
            order.Sans,
            order.DcvMethod.Value,
            order.ApproverEmail,
            order.Organization,
            order.ApproverEmails);
    }
}
