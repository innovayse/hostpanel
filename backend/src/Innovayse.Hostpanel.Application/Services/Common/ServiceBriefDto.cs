using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>The few facts of a service another module needs to act on it: whose it is, where it stands and how it is billed.</summary>
/// <param name="Id">The service.</param>
/// <param name="ClientId">The client that owns it.</param>
/// <param name="Status">Its lifecycle status.</param>
/// <param name="BillingCycle">Its billing cycle.</param>
public sealed record ServiceBriefDto(int Id, int ClientId, ServiceStatus Status, BillingCycle BillingCycle);
