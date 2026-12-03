using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>One product a certificate authority sells, as its plugin lists it.</summary>
/// <param name="Id">The authority's product id; a certificate product names it as its package.</param>
/// <param name="Name">The product's display name.</param>
/// <param name="ValidationLevel">How much the authority checks before it issues.</param>
/// <param name="Coverage">Which names one certificate covers.</param>
/// <param name="MaxSans">The most names besides the common name one certificate may carry.</param>
/// <param name="TermsMonths">The terms it is sold for, in months.</param>
/// <param name="Cost">The reseller cost of the shortest term, when the authority reports it.</param>
/// <param name="Currency">The ISO 4217 code of <paramref name="Cost"/>.</param>
public sealed record CertificateProductDto(
    string Id,
    string Name,
    CertificateValidationLevel ValidationLevel,
    CertificateCoverage Coverage,
    int MaxSans,
    IReadOnlyList<int> TermsMonths,
    decimal? Cost,
    string? Currency);
