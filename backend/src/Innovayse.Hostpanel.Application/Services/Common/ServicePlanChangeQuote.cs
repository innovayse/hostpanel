using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>A quoted move to one plan: what the client is shown, and the options the request is made with.</summary>
/// <param name="Option">The plan with its amounts and its carried and dropped options, as shown to the client.</param>
/// <param name="Options">The options carried over and dropped, as <see cref="ServiceChangeRequest.Create"/> records them.</param>
public sealed record ServicePlanChangeQuote(ServicePlanChangeOptionDto Option, ServiceOptionCarryOver Options);
