using FluentValidation;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>The shape rules a certificate request's fields share in every validator that takes one: lengths and counts only; the content is checked by <see cref="CertificateRequestChecker"/>.</summary>
public static class CertificateRequestRules
{
    /// <summary>Adds the rules of a CSR field.</summary>
    /// <typeparam name="T">The validated message.</typeparam>
    /// <param name="rule">The rule of the field.</param>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <returns>The rule.</returns>
    public static IRuleBuilderOptions<T, string> MustBeCsrText<T>(this IRuleBuilder<T, string> rule, IStringLocalizer localizer)
    {
        return rule.NotEmpty().WithMessage(localizer["CertificateCsrRequired"])
            .MaximumLength(CertificateOrder.MaxCsrLength).WithMessage(localizer["CertificateCsrRequired"]);
    }

    /// <summary>Adds the rules of a list of names.</summary>
    /// <typeparam name="T">The validated message.</typeparam>
    /// <param name="rule">The rule of the field.</param>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <returns>The rule.</returns>
    public static IRuleBuilderOptions<T, IReadOnlyList<string>> MustBeNameList<T>(this IRuleBuilder<T, IReadOnlyList<string>> rule, IStringLocalizer localizer)
    {
        return rule.NotNull().WithMessage(localizer["CertificateNamesInvalid"])
            .Must(names => names is null || (names.Count <= CertificateOrder.MaxSans
                && names.All(name => !string.IsNullOrWhiteSpace(name) && name.Length <= CertificateOrder.MaxNameLength)))
            .WithMessage(localizer["CertificateNamesInvalid"]);
    }

    /// <summary>Adds the rules of the approver address: required for e-mail validation, and an address of a sane length.</summary>
    /// <typeparam name="T">The validated message.</typeparam>
    /// <param name="validator">The validator.</param>
    /// <param name="method">Reads the validation method.</param>
    /// <param name="approver">Reads the approver address.</param>
    /// <param name="localizer">The localizer of the messages.</param>
    public static void ApproverRules<T>(
        AbstractValidator<T> validator, Func<T, CertificateDcvMethod> method, System.Linq.Expressions.Expression<Func<T, string?>> approver, IStringLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var read = approver.Compile();
        validator.RuleFor(approver)
            .NotEmpty().When(x => method(x) is CertificateDcvMethod.Email).WithMessage(localizer["CertificateApproverRequired"])
            .MaximumLength(CertificateOrder.MaxEmailLength).WithMessage(localizer["CertificateApproverRequired"])
            .EmailAddress().When(x => !string.IsNullOrEmpty(read(x))).WithMessage(localizer["CertificateApproverRequired"]);
    }

    /// <summary>
    /// Adds the rules of the approver map: at most one entry per name an order may carry, each a name and an address of a sane
    /// length. Which names and addresses fit the CSR is checked by <see cref="CertificateRequestChecker"/>.
    /// </summary>
    /// <typeparam name="T">The validated message.</typeparam>
    /// <param name="rule">The rule of the field.</param>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <returns>The rule.</returns>
    public static IRuleBuilderOptions<T, IReadOnlyDictionary<string, string>?> MustBeApproverMap<T>(
        this IRuleBuilder<T, IReadOnlyDictionary<string, string>?> rule, IStringLocalizer localizer)
    {
        return rule.Must(map => map is null || (map.Count <= CertificateOrder.MaxSans + 1 && map.All(entry =>
                !string.IsNullOrWhiteSpace(entry.Key) && entry.Key.Length <= CertificateOrder.MaxNameLength
                && !string.IsNullOrWhiteSpace(entry.Value) && entry.Value.Length <= CertificateOrder.MaxEmailLength)))
            .WithMessage(localizer["CertificateApproverRequired"]);
    }

    /// <summary>Adds the rules of an organization: every required field present and of a sane length, a two letter country code and an e-mail address.</summary>
    /// <typeparam name="T">The validated message.</typeparam>
    /// <param name="rule">The rule of the field.</param>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <returns>The rule.</returns>
    public static IRuleBuilderOptions<T, CertificateOrganization?> MustBeOrganization<T>(this IRuleBuilder<T, CertificateOrganization?> rule, IStringLocalizer localizer)
    {
        return rule.Must(org => org is null || IsWellFormed(org)).WithMessage(localizer["CertificateOrganizationInvalid"]);
    }

    /// <summary>Tells whether an organization's fields have a usable shape.</summary>
    /// <param name="org">The organization.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    private static bool IsWellFormed(CertificateOrganization org)
    {
        static bool Required(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= CertificateOrganization.MaxFieldLength;
        static bool Optional(string? value) => value is null || value.Length <= CertificateOrganization.MaxFieldLength;

        // The contact's name in parts is optional for an older client, but given as a pair: one part alone is not a name.
        var nameParts = (org.GivenName, org.FamilyName) is (null, null)
            || (Required(org.GivenName) && Required(org.FamilyName));

        return Required(org.OrganizationName) && Required(org.AddressLine) && Required(org.City) && Optional(org.Region)
            && Optional(org.PostalCode) && Optional(org.OrganizationDivision) && nameParts && Required(org.Phone) && Required(org.ContactName) && Required(org.ContactPhone)
            && org.CountryCode is { Length: 2 } country && country.All(char.IsAsciiLetterUpper)
            && Required(org.ContactEmail) && org.ContactEmail.Length <= CertificateOrder.MaxEmailLength
            && org.ContactEmail.IndexOf('@') > 0 && org.ContactEmail.IndexOf('@') == org.ContactEmail.LastIndexOf('@');
    }
}
