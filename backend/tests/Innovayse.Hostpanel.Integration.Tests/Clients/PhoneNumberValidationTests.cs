using FluentValidation.TestHelper;
using Innovayse.Hostpanel.Application.Clients.Commands.AddContact;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Application.Domains.Commands.ModifyDomainContact;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Infrastructure.Phones;
using Innovayse.Hostpanel.Integration.Tests.Shared;

namespace Innovayse.Hostpanel.Integration.Tests.Clients;

/// <summary>
/// The phone rule the client, contact and domain contact forms share: a valid number passes, international or national
/// for the address country; anything else is refused with <c>PhoneNumberInvalid</c>; an optional blank number passes.
/// An edit of a stored number refuses only a changed one that does not parse.
/// </summary>
public sealed class PhoneNumberValidationTests
{
    /// <summary>The message the rule reports, as the echo localizer renders its key.</summary>
    private const string Invalid = "text:PhoneNumberInvalid";

    /// <summary>The localizer that echoes the key a rule asked for.</summary>
    private static readonly EchoLocalizer<ApplicationValidationMessages> Localizer = new();

    /// <summary>The phone adapter the validators use.</summary>
    private static readonly PhoneNumberNormalizer Phones = new();

    /// <summary>A valid number passes, international or national for the address country.</summary>
    /// <param name="phone">The phone number.</param>
    /// <param name="country">The address country.</param>
    [Theory]
    [InlineData("+374 10 123456", null)]
    [InlineData("010 123456", "AM")]
    [InlineData("(202) 555-0123", "US")]
    public void ValidNumber_Passes(string phone, string? country)
    {
        new AddContactValidator(Localizer, Phones)
            .TestValidate(Contact(phone, country))
            .ShouldNotHaveValidationErrorFor(x => x.Phone);
    }

    /// <summary>An optional phone left blank passes.</summary>
    /// <param name="phone">A blank phone number.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankOptionalNumber_Passes(string? phone)
    {
        new AddContactValidator(Localizer, Phones)
            .TestValidate(Contact(phone, "AM"))
            .ShouldNotHaveValidationErrorFor(x => x.Phone);
    }

    /// <summary>A number that is not valid, or a national number without a country to read it in, is refused.</summary>
    /// <param name="phone">The phone number.</param>
    /// <param name="country">The address country.</param>
    [Theory]
    [InlineData("call me", "AM")]
    [InlineData("+10000000000", "US")]
    [InlineData("010 123456", null)]
    [InlineData("+374 10 123456 ext. 12", "AM")]
    public void InvalidNumber_IsRefused(string phone, string? country)
    {
        new AddContactValidator(Localizer, Phones)
            .TestValidate(Contact(phone, country))
            .ShouldHaveValidationErrorFor(x => x.Phone)
            .WithErrorMessage(Invalid);
    }

    /// <summary>
    /// An edited number is judged against the stored one: an unchanged legacy value is kept, a changed one must parse, and a
    /// valid one is stored in E.164.
    /// </summary>
    /// <param name="phone">The number as submitted.</param>
    /// <param name="stored">The value stored today.</param>
    /// <param name="accepted">Whether the edit is accepted.</param>
    /// <param name="expected">The value stored when it is.</param>
    [Theory]
    [InlineData("ask reception", "ask reception", true, "ask reception")]
    [InlineData("  ask reception ", "ask reception", true, "ask reception")]
    [InlineData("call me later", "ask reception", false, null)]
    [InlineData("call me later", null, false, null)]
    [InlineData("010 123456", "ask reception", true, "+37410123456")]
    [InlineData("", "ask reception", true, null)]
    public void EditedNumber_IsJudgedAgainstTheStoredOne(string phone, string? stored, bool accepted, string? expected)
    {
        Phones.TryToStoredPhone(phone, "AM", stored, out var value).Should().Be(accepted);
        value.Should().Be(expected);
    }

    /// <summary>The domain contact form refuses a number that is not valid for the contact country.</summary>
    [Fact]
    public void DomainContact_InvalidNumber_IsRefused()
    {
        var command = new ModifyDomainContactCommand(
            1, "Ada", "Lovelace", null, "ada@example.test", "12", "1 Main St", null, "Yerevan", "Yerevan", "0010", "AM");

        new ModifyDomainContactValidator(Localizer, Phones)
            .TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Phone)
            .WithErrorMessage(Invalid);
    }

    /// <summary>Builds a contact command with the phone and address country under test.</summary>
    /// <param name="phone">The phone number.</param>
    /// <param name="country">The address country.</param>
    /// <returns>The command.</returns>
    private static AddContactCommand Contact(string? phone, string? country) => new(
        1, "Ada", "Lovelace", null, "ada@example.test", phone, ContactType.General,
        new PostalAddress(null, null, null, null, null, country),
        new ContactNotifications(true, true, true, true, true, false));
}
