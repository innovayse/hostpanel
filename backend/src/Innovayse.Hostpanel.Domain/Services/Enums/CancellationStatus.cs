namespace Innovayse.Hostpanel.Domain.Services.Enums;

/// <summary>Lifecycle status of a cancellation request.</summary>
public enum CancellationStatus
{
    /// <summary>The cancellation request is pending and has not been processed.</summary>
    Open = 0,

    /// <summary>The cancellation request has been processed and closed.</summary>
    Closed = 1,

    /// <summary>The cancellation request was taken back before it took effect; it no longer counts as pending.</summary>
    Withdrawn = 2,
}
