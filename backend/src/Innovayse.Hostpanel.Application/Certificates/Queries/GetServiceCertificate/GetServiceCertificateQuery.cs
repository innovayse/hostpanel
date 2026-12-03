namespace Innovayse.Hostpanel.Application.Certificates.Queries.GetServiceCertificate;

/// <summary>Query for staff to read the certificate of any service, with the authority's references.</summary>
/// <param name="ServiceId">Primary key of the service.</param>
public sealed record GetServiceCertificateQuery(int ServiceId);
