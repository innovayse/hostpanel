using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// Checks a certificate request against its CSR and the product before anything is ordered, so the client hears about a
/// mistake at once instead of after the authority refuses it: the names the client lists are exactly the CSR's, every name has
/// a valid shape, the product covers them, the validation method fits, and an organization is given when the product needs one.
/// Pure and free of I/O.
/// </summary>
public static class CertificateRequestChecker
{
    /// <summary>Checks a request.</summary>
    /// <param name="product">The product the certificate is ordered as.</param>
    /// <param name="csr">What the CSR asks for (see <see cref="CsrInspector"/>).</param>
    /// <param name="requestedSans">The names besides the common name the client listed.</param>
    /// <param name="dcvMethod">The validation method.</param>
    /// <param name="approverEmail">The approver address for e-mail validation.</param>
    /// <param name="organization">The organization the client gave, if any.</param>
    /// <param name="approverEmails">
    /// The approver address per name for e-mail validation, if any. Each name must be the common name or one of the SANs, and each
    /// address must be at that name or one of its parents; a name it does not list uses <paramref name="approverEmail"/>.
    /// </param>
    /// <returns>
    /// The checked request (the organization dropped for a domain validation product), or <c>CERTIFICATE_CSR_SANS_MISMATCH</c>,
    /// <c>CERTIFICATE_NAME_INVALID</c>, <c>CERTIFICATE_TOO_MANY_NAMES</c>, <c>CERTIFICATE_DCV_METHOD_NOT_ALLOWED</c>,
    /// <c>CERTIFICATE_DCV_APPROVER_INVALID</c> or <c>CERTIFICATE_ORGANIZATION_REQUIRED</c>.
    /// </returns>
    public static Result<CheckedCertificateRequest> Check(
        CertificateProductDto product,
        CsrInfo csr,
        IReadOnlyList<string> requestedSans,
        CertificateDcvMethod dcvMethod,
        string? approverEmail,
        CertificateOrganization? organization,
        IReadOnlyDictionary<string, string>? approverEmails = null)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(csr);
        ArgumentNullException.ThrowIfNull(requestedSans);

        // What is ordered is exactly what the client sees: the listed names and the CSR's names are the same set.
        var requested = requestedSans.Select(CertificateNameRules.Normalize)
            .Where(name => !string.Equals(name, csr.CommonName, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (!requested.ToHashSet(StringComparer.Ordinal).SetEquals(csr.Sans))
        {
            return Fail(HostpanelErrorCodes.CERTIFICATE_CSR_SANS_MISMATCH);
        }

        var wildcard = product.Coverage is CertificateCoverage.Wildcard;
        var names = csr.Sans.Prepend(csr.CommonName).ToList();
        if (names.Any(name => !CertificateNameRules.IsValid(name, wildcard))
            || (wildcard && !CertificateNameRules.IsWildcard(csr.CommonName)))
        {
            return Fail(HostpanelErrorCodes.CERTIFICATE_NAME_INVALID);
        }

        if (!FitsCoverage(product, csr))
        {
            return Fail(HostpanelErrorCodes.CERTIFICATE_TOO_MANY_NAMES);
        }

        // Control of a wildcard name cannot be proven with a file on one host.
        if (dcvMethod is CertificateDcvMethod.Http && names.Any(CertificateNameRules.IsWildcard))
        {
            return Fail(HostpanelErrorCodes.CERTIFICATE_DCV_METHOD_NOT_ALLOWED);
        }

        string? approver = null;
        Dictionary<string, string>? approvers = null;
        if (dcvMethod is CertificateDcvMethod.Email)
        {
            approver = approverEmail?.Trim().ToLowerInvariant();
            approvers = NormalizeApprovers(approverEmails, names);
            if (approvers is null && approverEmails is { Count: > 0 })
            {
                return Fail(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
            }

            // Every name is mailed at its own approver, or else at the shared one, and an authority mails only an address at the
            // name or one of its parents.
            var allApproved = names.All(name => IsApproverFor(
                approvers is not null && approvers.TryGetValue(name, out var own) ? own : approver, CertificateNameRules.BaseName(name)));
            if (!IsApproverFor(approver, CertificateNameRules.BaseName(csr.CommonName)) || !allApproved)
            {
                return Fail(HostpanelErrorCodes.CERTIFICATE_DCV_APPROVER_INVALID);
            }
        }

        var needsOrganization = product.ValidationLevel is not CertificateValidationLevel.Domain;
        if (needsOrganization && organization is null)
        {
            return Fail(HostpanelErrorCodes.CERTIFICATE_ORGANIZATION_REQUIRED);
        }

        return Result<CheckedCertificateRequest>.Success(new CheckedCertificateRequest(
            csr.CommonName, csr.Sans, dcvMethod, approver, needsOrganization ? organization : null, approvers));
    }

    /// <summary>Tells whether the names fit the product: a single name product takes at most the common name's www twin beyond its own maximum.</summary>
    /// <param name="product">The product.</param>
    /// <param name="csr">The CSR.</param>
    /// <returns><see langword="true"/> when they fit.</returns>
    private static bool FitsCoverage(CertificateProductDto product, CsrInfo csr)
    {
        if (csr.Sans.Count <= product.MaxSans)
        {
            return true;
        }

        if (product.Coverage is not CertificateCoverage.Single || csr.Sans.Count != 1)
        {
            return false;
        }

        var name = csr.CommonName;
        var twin = name.StartsWith("www.", StringComparison.Ordinal) ? name["www.".Length..] : "www." + name;
        return string.Equals(csr.Sans[0], twin, StringComparison.Ordinal);
    }

    /// <summary>
    /// Normalizes an approver map: names and addresses lower case, each name one of the request's names. An empty map is none.
    /// </summary>
    /// <param name="approverEmails">The map the client gave.</param>
    /// <param name="names">The request's names, the common name first.</param>
    /// <returns>The map, or <see langword="null"/> when none was given or one of its names is not the request's.</returns>
    private static Dictionary<string, string>? NormalizeApprovers(IReadOnlyDictionary<string, string>? approverEmails, IReadOnlyList<string> names)
    {
        if (approverEmails is not { Count: > 0 })
        {
            return null;
        }

        var normalized = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, address) in approverEmails)
        {
            var key = CertificateNameRules.Normalize(name);
            if (!names.Contains(key, StringComparer.Ordinal) || !normalized.TryAdd(key, address?.Trim().ToLowerInvariant() ?? string.Empty))
            {
                return null;
            }
        }

        return normalized;
    }

    /// <summary>Tells whether an approver address is at the domain or one of its parents, the only addresses an authority mails.</summary>
    /// <param name="approver">The address, lower case.</param>
    /// <param name="domain">The name being validated, without a wildcard.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsApproverFor(string? approver, string domain)
    {
        if (string.IsNullOrEmpty(approver) || approver.Length > CertificateOrder.MaxEmailLength)
        {
            return false;
        }

        var at = approver.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != approver.LastIndexOf('@') || at == approver.Length - 1)
        {
            return false;
        }

        var mailDomain = approver[(at + 1)..];
        return CertificateNameRules.IsValid(mailDomain, allowWildcard: false)
            && (string.Equals(mailDomain, domain, StringComparison.Ordinal) || domain.EndsWith("." + mailDomain, StringComparison.Ordinal));
    }

    /// <summary>Builds a failure.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The failure.</returns>
    private static Result<CheckedCertificateRequest> Fail(string code) => Result<CheckedCertificateRequest>.FailureCode(code);
}
