using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using PhoneNumbers;

namespace Innovayse.Hostpanel.Infrastructure.Phones;

/// <summary>
/// The one <see cref="IPhoneNumberNormalizer"/>: parses and validates with libphonenumber, whose numbering-plan
/// metadata is maintained upstream, so the host carries no table of calling codes or trunk prefixes of its own.
/// Stateless and thread-safe; <see cref="PhoneNumberUtil"/> is a shared, immutable singleton.
/// </summary>
public sealed class PhoneNumberNormalizer : IPhoneNumberNormalizer
{
    /// <summary>The longest input that is parsed at all; anything longer is not a phone number and is refused before parsing.</summary>
    public const int MaxInputLength = 50;

    /// <summary>The region libphonenumber uses for "unknown": only a number with a country calling code parses.</summary>
    private const string UnknownRegion = "ZZ";

    /// <summary>The parser and its metadata.</summary>
    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    /// <inheritdoc/>
    public NormalizedPhoneNumber? Normalize(string? phone, string? country)
    {
        if (string.IsNullOrWhiteSpace(phone) || phone.Length > MaxInputLength)
        {
            return null;
        }

        PhoneNumber parsed;
        try
        {
            parsed = Util.Parse(phone.Trim(), RegionOf(country));
        }
        catch (NumberParseException)
        {
            return null;
        }

        // E.164 has no room for an extension: storing the number without it would silently drop what the person typed.
        if (parsed.HasExtension || !Util.IsValidNumber(parsed))
        {
            return null;
        }

        var region = Util.GetRegionCodeForNumber(parsed);
        return new NormalizedPhoneNumber(
            Util.Format(parsed, PhoneNumberFormat.E164),
            parsed.CountryCode,
            Util.GetNationalSignificantNumber(parsed),
            region is null or UnknownRegion or "001" ? null : region);
    }

    /// <summary>Maps the address country to the default region libphonenumber reads a national number in.</summary>
    /// <param name="country">The ISO 3166-1 alpha-2 code, or <see langword="null"/>.</param>
    /// <returns>The upper-case code when it is two ASCII letters; otherwise the unknown region.</returns>
    private static string RegionOf(string? country)
    {
        var code = country?.Trim();
        return code is { Length: 2 } && char.IsAsciiLetter(code[0]) && char.IsAsciiLetter(code[1])
            ? code.ToUpperInvariant()
            : UnknownRegion;
    }
}
