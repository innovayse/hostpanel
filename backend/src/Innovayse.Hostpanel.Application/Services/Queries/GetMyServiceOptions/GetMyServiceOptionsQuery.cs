using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Services.Queries.GetMyServiceOptions;

/// <summary>Returns the configurable options of one of the calling client's services.</summary>
/// <param name="ServiceId">The service primary key; refused unless the caller owns it.</param>
public sealed record GetMyServiceOptionsQuery(int ServiceId) : ICallerScopedServiceMessage;
