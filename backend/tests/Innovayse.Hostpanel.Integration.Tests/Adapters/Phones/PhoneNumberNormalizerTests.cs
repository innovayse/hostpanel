using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Infrastructure.Phones;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Phones;

/// <summary>
/// The phone number adapter: what a person types becomes E.164 with its parts, read in the address country when it has no
/// country calling code, and anything that is not a valid number is refused rather than stored half-understood.
/// </summary>
public sealed class PhoneNumberNormalizerTests
{
    /// <summary>The adapter under test; stateless.</summary>
    private readonly PhoneNumberNormalizer _phones = new();

    /// <summary>An international number parses whatever its formatting, and the address country does not change it.</summary>
    /// <param name="typed">The number as typed.</param>
    /// <param name="country">The address country.</param>
    [Theory]
    [InlineData("+374 10 123456", null)]
    [InlineData("+374-10-123-456", "US")]
    [InlineData("+374.10123456", "AM")]
    [InlineData("(+374) 10 12 34 56", "")]
    [InlineData("  +37410123456  ", "am")]
    public void InternationalNumber_ParsesToE164(string typed, string? country)
    {
        var parsed = _phones.Normalize(typed, country);

        parsed.Should().NotBeNull();
        parsed!.E164.Should().Be("+37410123456");
        parsed.CountryCallingCode.Should().Be(374);
        parsed.NationalNumber.Should().Be("10123456");
        parsed.Country.Should().Be("AM");
    }

    /// <summary>A national number is read in the address country, its trunk prefix dropped.</summary>
    [Fact]
    public void NationalNumber_IsReadInTheAddressCountry()
    {
        var parsed = _phones.Normalize("010 123456", "AM");

        parsed.Should().NotBeNull();
        parsed!.E164.Should().Be("+37410123456");
        parsed.NationalNumber.Should().Be("10123456");
    }

    /// <summary>The same kind of national digits in another country are another number.</summary>
    [Fact]
    public void NationalNumber_DependsOnTheCountry()
    {
        var parsed = _phones.Normalize("(202) 555-0123", "US");

        parsed.Should().NotBeNull();
        parsed!.E164.Should().Be("+12025550123");
        parsed.CountryCallingCode.Should().Be(1);
        parsed.NationalNumber.Should().Be("2025550123");
    }

    /// <summary>Without a usable country only an international number can be read.</summary>
    /// <param name="country">A missing or unusable country.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ARM")]
    [InlineData("1A")]
    public void NationalNumber_WithoutAUsableCountry_IsRefused(string? country)
    {
        _phones.Normalize("010 123456", country).Should().BeNull();
    }

    /// <summary>Text that is not a valid phone number is refused, and so is a number with an extension E.164 cannot hold.</summary>
    /// <param name="typed">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("call me")]
    [InlineData("+10000000000")]
    [InlineData("+374 00 000000")]
    [InlineData("+1234")]
    [InlineData("+374 10 123456 ext. 12")]
    public void InvalidNumber_IsRefused(string? typed)
    {
        _phones.Normalize(typed, "AM").Should().BeNull();
    }

    /// <summary>Input longer than any phone number is refused before it is parsed.</summary>
    [Fact]
    public void OverlongInput_IsRefused()
    {
        _phones.Normalize("+374 " + new string('1', PhoneNumberNormalizer.MaxInputLength), "AM").Should().BeNull();
    }

    /// <summary>The stored form is E.164 for a valid number, nothing for a blank one, and the trimmed text for one nobody can read.</summary>
    [Fact]
    public void ToStoredPhone_StoresE164AndKeepsWhatItCannotRead()
    {
        _phones.ToStoredPhone("+374 10 123456", null).Should().Be("+37410123456");
        _phones.ToStoredPhone("010 123456", "AM").Should().Be("+37410123456");
        _phones.ToStoredPhone("  ", "AM").Should().BeNull();
        _phones.ToStoredPhone(null, "AM").Should().BeNull();
        _phones.ToStoredPhone(" ask reception ", "AM").Should().Be("ask reception");
    }
}
