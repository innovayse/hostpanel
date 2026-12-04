namespace Innovayse.Hostpanel.Domain.Certificates;

/// <summary>
/// The organization and its verification contact a client gives for an organization or extended validation certificate. It is
/// personal data: it is kept only on the certificate order it was given for, passed to the certificate plugin, and never logged.
/// </summary>
/// <param name="OrganizationName">The registered name of the organization.</param>
/// <param name="AddressLine">The street address.</param>
/// <param name="City">The city.</param>
/// <param name="Region">The state or region, or <see langword="null"/>.</param>
/// <param name="PostalCode">The postal code, or <see langword="null"/>.</param>
/// <param name="CountryCode">The ISO 3166-1 alpha-2 country code, upper case.</param>
/// <param name="Phone">The organization's phone number.</param>
/// <param name="ContactName">The name of the person the authority calls.</param>
/// <param name="ContactEmail">The e-mail address of that person.</param>
/// <param name="ContactPhone">The phone number of that person.</param>
/// <param name="GivenName">The given name of that person, or <see langword="null"/> when only <paramref name="ContactName"/> is known.</param>
/// <param name="FamilyName">The family name of that person, or <see langword="null"/> when only <paramref name="ContactName"/> is known.</param>
/// <param name="OrganizationDivision">The organizational unit to show on the certificate, or <see langword="null"/>.</param>
public sealed record CertificateOrganization(
    string OrganizationName,
    string AddressLine,
    string City,
    string? Region,
    string? PostalCode,
    string CountryCode,
    string Phone,
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string? GivenName = null,
    string? FamilyName = null,
    string? OrganizationDivision = null)
{
    /// <summary>The longest text a field holds, in characters.</summary>
    public const int MaxFieldLength = 200;

    /// <summary>Prints the organization name only, so a log line or an exception never carries the contact.</summary>
    /// <returns>The organization name.</returns>
    public override string ToString() => $"{nameof(CertificateOrganization)} {{ {nameof(OrganizationName)} = {OrganizationName} }}";
}
