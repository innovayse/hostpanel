namespace Innovayse.Hostpanel.Application.Common;

/// <summary>A valid phone number in ITU-T E.164 form, with its parts; what <c>IPhoneNumberNormalizer</c> answers.</summary>
/// <param name="E164">The number as a plus sign and at most 15 digits, for example <c>+37410123456</c>. This is the stored form.</param>
/// <param name="CountryCallingCode">The country calling code, for example <c>374</c>.</param>
/// <param name="NationalNumber">The national significant number, digits only and without a trunk prefix, for example <c>10123456</c>.</param>
/// <param name="Country">The ISO 3166-1 alpha-2 code of the country the number belongs to, or <see langword="null"/> for a non-geographic number.</param>
public sealed record NormalizedPhoneNumber(string E164, int CountryCallingCode, string NationalNumber, string? Country);
