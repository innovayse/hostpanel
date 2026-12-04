namespace Innovayse.Hostpanel.Domain.Certificates.Enums;

/// <summary>Which names one certificate of a product covers.</summary>
public enum CertificateCoverage
{
    /// <summary>One name.</summary>
    Single = 0,

    /// <summary>Several names, up to the product's maximum.</summary>
    MultiDomain = 1,

    /// <summary>A wildcard name.</summary>
    Wildcard = 2,
}
