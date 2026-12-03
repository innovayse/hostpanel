using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Clients.Events;

/// <summary>
/// Domain event raised when the sign-in e-mail address of a <see cref="Client"/> changed. The address lives with the
/// account, not on the client row, so whoever changes it records the change through
/// <see cref="Client.RecordEmailChanged"/>. The address itself is not carried.
/// </summary>
/// <param name="ClientId">The client whose address changed.</param>
/// <param name="OccurredAt">When the change was made, UTC, as the caller of the domain method read it.</param>
public record ClientEmailChangedEvent(int ClientId, DateTimeOffset OccurredAt) : IDomainEvent;
