namespace Innovayse.Hostpanel.Domain.Provisioning.Enums;

/// <summary>The state a licence vendor reports for a licence.</summary>
public enum LicenceState
{
    /// <summary>The licence is valid and in use.</summary>
    Active = 1,

    /// <summary>The vendor accepted the order and has not finished issuing the licence.</summary>
    Pending = 2,

    /// <summary>The vendor has suspended the licence.</summary>
    Suspended = 3,

    /// <summary>The licence ran out.</summary>
    Expired = 4,

    /// <summary>The licence was cancelled.</summary>
    Cancelled = 5,
}
