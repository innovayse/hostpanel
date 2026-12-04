namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>Classifies financial transactions recorded against an <see cref="Invoice"/>.</summary>
public enum InvoiceTransactionType
{
    /// <summary>A payment made towards the invoice balance.</summary>
    Payment = 0,

    /// <summary>A refund returned to the client.</summary>
    Refund = 1,

    /// <summary>A credit applied to reduce the invoice balance.</summary>
    Credit = 2,

    /// <summary>
    /// A payment the gateway took back after it was recorded (it failed after confirmation, or the payer charged it back).
    /// It cancels that much of the recorded payments, so the invoice owes it again; it is not a refund the host made.
    /// </summary>
    Reversal = 3,
}
