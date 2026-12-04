using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.DownloadMyCertificate;

/// <summary>Query for a signed-in client to download the issued certificate of one of their services: the certificate and its chain, never a key.</summary>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
public sealed record DownloadMyCertificateQuery(int ServiceId) : ICallerScopedServiceMessage;
