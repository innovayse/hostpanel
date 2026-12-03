using Innovayse.Hostpanel.Application.Clients.Commands.AddContact;
using Innovayse.Hostpanel.Application.Clients.Commands.UpdateContact;
using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients;

namespace Innovayse.Hostpanel.Application.Clients.Extensions;

/// <summary>Turns the contact commands into the typed input the <see cref="Client"/> aggregate takes.</summary>
public static class ContactDetailsExtensions
{
    /// <summary>Builds the contact input of an add command, with the phone number in its stored form.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="phones">Parses the phone number into E.164.</param>
    /// <returns>The contact input.</returns>
    public static ContactDetails ToDetails(this AddContactCommand cmd, IPhoneNumberNormalizer phones) => new(
        cmd.FirstName,
        cmd.LastName,
        cmd.CompanyName,
        cmd.Email,
        phones.ToStoredPhone(cmd.Phone, cmd.Address.Country),
        cmd.Type,
        cmd.Address,
        cmd.Notifications);

    /// <summary>Builds the contact input of an update command.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="phone">The phone number in its stored form, as the handler resolved it against the stored one.</param>
    /// <returns>The contact input.</returns>
    public static ContactDetails ToDetails(this UpdateContactCommand cmd, string? phone) => new(
        cmd.FirstName,
        cmd.LastName,
        cmd.CompanyName,
        cmd.Email,
        phone,
        cmd.Type,
        cmd.Address,
        cmd.Notifications);
}
