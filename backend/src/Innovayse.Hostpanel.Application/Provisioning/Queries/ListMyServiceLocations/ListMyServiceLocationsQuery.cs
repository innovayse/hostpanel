using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListMyServiceLocations;

/// <summary>
/// Names every location the product of one of the calling client's services allows, so the service screen shows the location its
/// server stands in by name, whether the product fixes it or lets the client choose.
/// </summary>
/// <param name="ServiceId">The service primary key; refused unless the caller owns it.</param>
public sealed record ListMyServiceLocationsQuery(int ServiceId) : ICallerScopedServiceMessage;
