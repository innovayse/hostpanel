namespace Innovayse.Hostpanel.Application.Billing.Commands.RetryAccountingEvent;

/// <summary>Command to deliver a failed accounting event record again, with a fresh allowance of attempts.</summary>
/// <param name="RecordId">The record to retry; set from the route.</param>
public sealed record RetryAccountingEventCommand(int RecordId);
