using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyLicence;

/// <summary>Reads the licence behind one service live from the vendor, for the client who owns the service.</summary>
/// <param name="ServiceId">Client service primary key.</param>
public sealed record GetMyLicenceQuery(int ServiceId) : ICallerScopedServiceMessage;
