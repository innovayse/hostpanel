using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients;

namespace Innovayse.Hostpanel.Application.Clients.Extensions;

/// <summary>Turns a person as typed, or as the account holds them, into the form that is stored.</summary>
public static class ContactPersonExtensions
{
    /// <summary>Builds the stored form of a validated person: trimmed, with the phone number in E.164 form.</summary>
    /// <param name="person">The person as sent, already validated by <see cref="ContactPersonValidator"/>.</param>
    /// <param name="phones">Parses the phone number.</param>
    /// <returns>The person to store.</returns>
    public static ContactPerson ToStored(this ContactPersonDto person, IPhoneNumberNormalizer phones)
    {
        ArgumentNullException.ThrowIfNull(person);

        return new ContactPerson(
            person.FirstName.Trim(), person.LastName.Trim(), phones.ToStoredPhone(person.Phone, country: null), person.Email.Trim());
    }

    /// <summary>Builds the person who owns an account, from the account's own details.</summary>
    /// <param name="client">The account.</param>
    /// <returns>The owner, without a phone number when the account has none.</returns>
    public static ContactPerson ToContactPerson(this ClientDto client)
    {
        ArgumentNullException.ThrowIfNull(client);

        return new ContactPerson(client.FirstName, client.LastName, client.Phone, client.Email);
    }
}
