using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// A gateway reversed a payment that had taken more than its invoice owed, and the part beyond the invoice, which had gone to
/// the client's credit balance, could not all be taken back off it: the client had spent it. The invoice reversal and what
/// the balance did hold are recorded; the shortfall is left for staff to settle with the client. Published once, after the
/// save that recorded the reversal, which clears the session so it is never reversed again.
/// </summary>
/// <param name="InvoiceId">The invoice whose payment was reversed.</param>
/// <param name="ClientId">The client the invoice belongs to.</param>
/// <param name="Module">The payment plugin id that took the money and took it back.</param>
/// <param name="Currency">ISO 4217 code of the amounts.</param>
/// <param name="TakenFromCredit">The part taken back off the client's balance.</param>
/// <param name="Shortfall">The part the balance could not cover.</param>
public sealed record GatewayReversalSurplusShortfallEvent(
    int InvoiceId, int ClientId, string Module, string Currency, decimal TakenFromCredit, decimal Shortfall) : IDomainEvent
{
    /// <summary>When the reversal was recorded, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
