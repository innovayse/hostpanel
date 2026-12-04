using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Clients.Events;

/// <summary>
/// Domain event raised when the phone number on an existing <see cref="Client"/> changed (set, replaced or cleared). The
/// number itself is not carried: whoever needs it reads the current one.
/// </summary>
/// <param name="ClientId">The client whose number changed.</param>
/// <param name="OccurredAt">When the change was made, UTC, as the caller of the domain method read it.</param>
public record ClientPhoneChangedEvent(int ClientId, DateTimeOffset OccurredAt) : IDomainEvent;
