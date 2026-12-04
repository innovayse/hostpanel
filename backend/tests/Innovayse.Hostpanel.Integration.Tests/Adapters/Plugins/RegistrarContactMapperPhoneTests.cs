using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Infrastructure.Plugins;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// The registrar contact a plugin receives carries the phone number in parts when it parses, so a plugin formats it
/// (for example the EPP <c>+CC.NNNN</c> form) without reading free text, and carries none when nobody can read it.
/// </summary>
public sealed class RegistrarContactMapperPhoneTests
{
    /// <summary>Builds a host contact with the given phone and country.</summary>
    /// <param name="phone">The stored phone number.</param>
    /// <param name="country">The contact country.</param>
    /// <returns>The contact.</returns>
    private static DomainContact Contact(string phone, string country) => new(
        "Ada", "Lovelace", null, "ada@example.test", phone, "1 Main St", null, "Yerevan", "Yerevan", "0010", country);

    /// <summary>A number stored in E.164 reaches the plugin in parts, and the free text is passed on unchanged.</summary>
    [Fact]
    public void E164Number_ReachesThePluginInParts()
    {
        var contact = RegistrarContactMapper.ToPlugin(Contact("+37410123456", "AM"));

        contact.Phone.Should().Be("+37410123456");
        contact.PhoneNumber.Should().NotBeNull();
        contact.PhoneNumber!.CountryCallingCode.Should().Be(374);
        contact.PhoneNumber.NationalNumber.Should().Be("10123456");
        contact.PhoneNumber.ToEpp().Should().Be("+374.10123456");
        contact.FaxNumber.Should().BeNull("the host keeps no fax number");
    }

    /// <summary>A number stored before normalisation, in national or EPP form, is read in the contact country.</summary>
    /// <param name="stored">The legacy stored value.</param>
    [Theory]
    [InlineData("010 123456")]
    [InlineData("+374.10123456")]
    public void LegacyNumber_IsReadInTheContactCountry(string stored)
    {
        RegistrarContactMapper.ToPlugin(Contact(stored, "AM")).PhoneNumber!.ToEpp().Should().Be("+374.10123456");
    }

    /// <summary>A number nobody can read reaches the plugin as text only, so the plugin decides what to do with it.</summary>
    [Fact]
    public void UnreadableNumber_HasNoParts()
    {
        var contact = RegistrarContactMapper.ToPlugin(Contact("ask reception", "AM"));

        contact.Phone.Should().Be("ask reception");
        contact.PhoneNumber.Should().BeNull();
    }
}
