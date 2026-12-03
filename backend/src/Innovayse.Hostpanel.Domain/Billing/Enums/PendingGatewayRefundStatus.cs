namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>Where one <see cref="PendingGatewayRefund"/> stands. Values start at 1; 0 is not a status.</summary>
public enum PendingGatewayRefundStatus
{
    /// <summary>The gateway accepted the refund and has not paid it out; its amount is reserved on the invoice.</summary>
    Pending = 1,

    /// <summary>The gateway paid it out and the refund is recorded on the invoice and the ledger. Final.</summary>
    Completed = 2,

    /// <summary>The gateway ended it without paying out (it expired or was cancelled); the reserved amount is released. Final.</summary>
    Failed = 3,

    /// <summary>
    /// The gateway paid it out but the invoice refused to record it (for example it is no longer refundable), so staff must
    /// resolve it by hand. Its amount stays reserved, because the money has left. Not checked again automatically.
    /// </summary>
    NeedsAttention = 4,
}
