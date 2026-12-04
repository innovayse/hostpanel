using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.GetMyCertificate;

/// <summary>Query for a signed-in client to read the certificate of one of their services: its status, names, validation steps and validity.</summary>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
public sealed record GetMyCertificateQuery(int ServiceId) : ICallerScopedServiceMessage;
