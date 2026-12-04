namespace Innovayse.Hostpanel.Domain.Certificates.Enums;

/// <summary>How much a certificate authority checks before it issues a certificate of a product.</summary>
public enum CertificateValidationLevel
{
    /// <summary>Domain validation.</summary>
    Domain = 0,

    /// <summary>Organization validation; the order needs an organization.</summary>
    Organization = 1,

    /// <summary>Extended validation; the order needs an organization.</summary>
    Extended = 2,
}
