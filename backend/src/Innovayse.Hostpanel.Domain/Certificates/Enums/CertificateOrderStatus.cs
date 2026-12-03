namespace Innovayse.Hostpanel.Domain.Certificates.Enums;

/// <summary>Where the certificate of a service stands, from the host's side. Stored by name.</summary>
public enum CertificateOrderStatus
{
    /// <summary>The service is active and waits for the client to submit a CSR; nothing is ordered yet.</summary>
    AwaitingConfiguration = 0,

    /// <summary>The order (or a renewal) is recorded and is being placed at the authority; a lost answer is retried under the same reference.</summary>
    Submitting = 1,

    /// <summary>The authority holds the order and has not started validation.</summary>
    Pending = 2,

    /// <summary>Validation runs at the authority.</summary>
    Validating = 3,

    /// <summary>The certificate is issued and stored.</summary>
    Issued = 4,

    /// <summary>The authority rejected the order.</summary>
    Rejected = 5,

    /// <summary>The certificate was revoked.</summary>
    Revoked = 6,

    /// <summary>The certificate is past its validity.</summary>
    Expired = 7,

    /// <summary>The order was cancelled before issuance.</summary>
    Cancelled = 8,

    /// <summary>
    /// A reissue of the issued certificate is claimed and sent to the authority; the issued certificate stays downloadable. An
    /// unanswered reissue stays here until the background job reads where the order stands.
    /// </summary>
    Reissuing = 9,
}
