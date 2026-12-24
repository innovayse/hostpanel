namespace Innovayse.Hostpanel.Application.Services.Commands.TerminateService.Enums;

/// <summary>Why a service is terminated, as the activity log words it.</summary>
public enum TerminationSource
{
    /// <summary>Staff, or any path that does not say otherwise.</summary>
    Manual = 0,

    /// <summary>The service stayed suspended past the allowed days after an overdue invoice.</summary>
    Overdue = 1,

    /// <summary>The client cancelled and the end of the billing cycle came.</summary>
    Cancellation = 2,

    /// <summary>A free trial ended without becoming a paid service.</summary>
    Trial = 3,
}
