using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// Raised once when the renewal line of a paid invoice has extended a service: the paid period is the service's now. Modules
/// that renew something outside the host for the period (a certificate at its authority) start that renewal from here.
/// </summary>
/// <param name="ServiceId">The renewed client service.</param>
/// <param name="ClientId">The client the invoice belongs to.</param>
/// <param name="InvoiceId">The paid invoice.</param>
/// <param name="InvoiceItemId">The renewal line that was applied.</param>
public record ServiceRenewalAppliedEvent(int ServiceId, int ClientId, int InvoiceId, int InvoiceItemId) : IDomainEvent
{
    /// <summary>When the renewal was applied, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
