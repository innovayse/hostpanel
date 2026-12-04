using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Common.Extensions;

/// <summary>The one rule for the form a phone number is stored in.</summary>
public static class PhoneNumberNormalizerExtensions
{
    /// <summary>
    /// Answers the form a phone number is stored in: <see langword="null"/> for a blank number, E.164 for one that parses,
    /// and the trimmed text for one that does not. A command refuses a new or changed number that does not parse, so a form
    /// stores E.164 for every number it changes; a bulk import keeps legacy text it cannot read, rather than losing it.
    /// </summary>
    /// <param name="phones">Parses and validates the number.</param>
    /// <param name="phone">The number as typed.</param>
    /// <param name="country">The ISO 3166-1 alpha-2 country of the address the number belongs to, or <see langword="null"/>.</param>
    /// <returns>The value to store.</returns>
    public static string? ToStoredPhone(this IPhoneNumberNormalizer phones, string? phone, string? country)
    {
        ArgumentNullException.ThrowIfNull(phones);

        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        return phones.Normalize(phone, country)?.E164 ?? phone.Trim();
    }

    /// <summary>
    /// Answers the form an edited phone number is stored in, refusing a number that does not parse only when it differs
    /// from the one already stored. A legacy value saved before numbers were validated stays saveable as it is, so editing
    /// any other field of the form never fails on it; a new or changed number must be valid.
    /// </summary>
    /// <param name="phones">Parses and validates the number.</param>
    /// <param name="phone">The number as submitted.</param>
    /// <param name="country">The ISO 3166-1 alpha-2 country of the address the number belongs to, or <see langword="null"/>.</param>
    /// <param name="stored">The value stored today, or <see langword="null"/> when there is none.</param>
    /// <param name="value">The value to store; <see langword="null"/> for a blank number or when the number is refused.</param>
    /// <returns><see langword="false"/> when the number was changed to one that does not parse.</returns>
    public static bool TryToStoredPhone(
        this IPhoneNumberNormalizer phones, string? phone, string? country, string? stored, out string? value)
    {
        ArgumentNullException.ThrowIfNull(phones);

        value = phones.ToStoredPhone(phone, country);
        if (value is null
            || string.Equals(value, stored?.Trim(), StringComparison.Ordinal)
            || phones.Normalize(phone, country) is not null)
        {
            return true;
        }

        value = null;
        return false;
    }
}
