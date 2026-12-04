namespace Innovayse.Hostpanel.Domain.Certificates.Enums;

/// <summary>Where one validation step of a certificate order stands.</summary>
public enum CertificateValidationStepStatus
{
    /// <summary>Waiting for the client or the authority.</summary>
    Pending = 0,

    /// <summary>Passed.</summary>
    Passed = 1,

    /// <summary>Failed; the client may fix it and the authority checks again.</summary>
    Failed = 2,
}
