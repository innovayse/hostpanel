namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>Parses a phone number as a person typed it and answers it in E.164 form, split into its parts.</summary>
/// <remarks>
/// The one place that decides whether a phone number is valid, so every form, import and registrar contact agrees.
/// The host stores the <see cref="NormalizedPhoneNumber.E164"/> form; the implementation lives in Infrastructure.
/// </remarks>
public interface IPhoneNumberNormalizer
{
    /// <summary>Parses and validates a phone number.</summary>
    /// <param name="phone">The number as typed: international (<c>+374 10 123456</c>, <c>00374...</c>) or national.</param>
    /// <param name="country">
    /// The ISO 3166-1 alpha-2 code of the country of the address the number belongs to, used only to read a number written
    /// without a country calling code; <see langword="null"/> or blank when unknown, then only an international number parses.
    /// </param>
    /// <returns>The number, or <see langword="null"/> when it is blank, cannot be parsed, is not a valid number, or carries an extension (E.164 has no room for one).</returns>
    public NormalizedPhoneNumber? Normalize(string? phone, string? country);
}
