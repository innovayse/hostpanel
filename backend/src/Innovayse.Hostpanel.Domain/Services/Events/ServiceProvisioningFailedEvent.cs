using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Services.Events;

/// <summary>
/// Creating a client's service on its server failed in a way that needs staff (the panel refused, no server fits, the
/// product lacks what the panel needs). The service stays Pending. Raised by whichever path provisions, whatever the
/// panel or platform; a create that is still running or whose outcome is unknown is retried and raises nothing.
/// </summary>
/// <param name="ServiceId">The service that could not be created.</param>
/// <param name="ClientId">The client who owns it.</param>
/// <param name="ErrorCode">The host error code of the failure, for staff; never the panel's own text.</param>
public record ServiceProvisioningFailedEvent(int ServiceId, int ClientId, string ErrorCode) : IDomainEvent
{
    /// <summary>When the attempt failed, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
