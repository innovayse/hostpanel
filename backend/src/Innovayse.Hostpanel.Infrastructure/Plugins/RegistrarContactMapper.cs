using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Infrastructure.Phones;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>The one mapping between the host's <see cref="DomainContact"/> and the SDK's <see cref="RegistrarContact"/>.</summary>
public static class RegistrarContactMapper
{
    /// <summary>Parses the stored phone number into the parts a plugin formats it from. Stateless, so one instance serves every call.</summary>
    private static readonly PhoneNumberNormalizer Phones = new();

    /// <summary>
    /// Maps a host contact to the one a plugin receives. <see cref="RegistrarContact.Phone"/> carries the number as stored;
    /// <see cref="RegistrarContact.PhoneNumber"/> carries it split into country calling code and national number when it
    /// parses (a number stored before phone numbers were normalised is read in the contact's country), and is
    /// <see langword="null"/> when it does not, so the plugin decides how to treat a number nobody could read.
    /// The host keeps no fax number, so <see cref="RegistrarContact.FaxNumber"/> stays <see langword="null"/>.
    /// </summary>
    /// <param name="contact">The host's contact.</param>
    /// <returns>The same details as a plugin contact.</returns>
    public static RegistrarContact ToPlugin(DomainContact contact)
    {
        ArgumentNullException.ThrowIfNull(contact);

        return new RegistrarContact(
            contact.FirstName,
            contact.LastName,
            contact.Organization,
            contact.Email,
            contact.Phone,
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country)
        {
            PhoneNumber = ToPluginPhone(contact.Phone, contact.Country),
        };
    }

    /// <summary>Maps the contacts of the roles; the host's financial contact is the SDK's billing contact.</summary>
    /// <param name="contacts">The host's contacts.</param>
    /// <returns>The same contacts for a plugin, without one for a role the host sends nobody for.</returns>
    public static RegistrarRoleContacts ToPlugin(DomainRoleContactDetails contacts)
    {
        ArgumentNullException.ThrowIfNull(contacts);

        return new RegistrarRoleContacts(
            contacts.Administrative is { } administrative ? ToPlugin(administrative) : null,
            contacts.Technical is { } technical ? ToPlugin(technical) : null,
            contacts.Financial is { } financial ? ToPlugin(financial) : null);
    }

    /// <summary>Maps the contact a plugin read to the host's contact.</summary>
    /// <param name="contact">The plugin's contact.</param>
    /// <returns>The same details as a host contact.</returns>
    public static DomainContact FromPlugin(RegistrarContact contact)
    {
        ArgumentNullException.ThrowIfNull(contact);

        return new DomainContact(
            contact.FirstName,
            contact.LastName,
            contact.Organization,
            contact.Email,
            contact.Phone,
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country);
    }

    /// <summary>Parses a stored phone number into the SDK's structured number.</summary>
    /// <param name="phone">The number as stored: E.164, or legacy text.</param>
    /// <param name="country">The contact's country, used only for a number without a country calling code.</param>
    /// <returns>The structured number, or <see langword="null"/> when the text is not a valid phone number.</returns>
    private static RegistrarPhone? ToPluginPhone(string? phone, string? country)
    {
        var parsed = Phones.Normalize(phone, country);
        return parsed is not null && RegistrarPhone.TryCreate(parsed.CountryCallingCode, parsed.NationalNumber, out var structured)
            ? structured
            : null;
    }
}
