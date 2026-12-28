using FluentValidation.TestHelper;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Infrastructure.Phones;
using Innovayse.Hostpanel.Integration.Tests.Shared;

namespace Innovayse.Hostpanel.Integration.Tests.Clients;

/// <summary>
/// The one rule <see cref="ContactPersonValidator"/> applies to a domain contact and to the payer of an order, without a
/// database.
/// </summary>
public sealed class ContactPersonValidatorTests
{
    /// <summary>Validator instance under test.</summary>
    private readonly ContactPersonValidator _validator = new(new EchoLocalizer<ApplicationValidationMessages>(), new PhoneNumberNormalizer());

    /// <summary>A complete person.</summary>
    private static readonly ContactPersonDto Valid = new("Ada", "Lovelace", "+374 10 123456", "ada@example.com");

    /// <summary>A complete person, with names exactly as long as the columns hold, passes.</summary>
    [Fact]
    public void CompletePerson_Passes()
    {
        var longest = new string('a', ContactPerson.NameMaxLength);

        _validator.TestValidate(Valid).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(Valid with { FirstName = longest, LastName = longest }).ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>A missing first name is refused.</summary>
    /// <param name="value">The value sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void FirstName_WhenMissing_IsRefused(string? value)
    {
        _validator.TestValidate(Valid with { FirstName = value! })
            .ShouldHaveValidationErrorFor(x => x.FirstName)
            .WithErrorMessage("text:ContactPersonFirstNameRequired");
    }

    /// <summary>A missing last name is refused.</summary>
    /// <param name="value">The value sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void LastName_WhenMissing_IsRefused(string? value)
    {
        _validator.TestValidate(Valid with { LastName = value! })
            .ShouldHaveValidationErrorFor(x => x.LastName)
            .WithErrorMessage("text:ContactPersonLastNameRequired");
    }

    /// <summary>A name longer than its column is refused.</summary>
    [Fact]
    public void Names_WhenTooLong_AreRefused()
    {
        var tooLong = new string('a', ContactPerson.NameMaxLength + 1);

        var result = _validator.TestValidate(Valid with { FirstName = tooLong, LastName = tooLong });

        result.ShouldHaveValidationErrorFor(x => x.FirstName).WithErrorMessage("text:ContactPersonFirstNameTooLong");
        result.ShouldHaveValidationErrorFor(x => x.LastName).WithErrorMessage("text:ContactPersonLastNameTooLong");
    }

    /// <summary>A missing phone number is refused.</summary>
    /// <param name="value">The value sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Phone_WhenMissing_IsRefused(string? value)
    {
        _validator.TestValidate(Valid with { Phone = value })
            .ShouldHaveValidationErrorFor(x => x.Phone)
            .WithErrorMessage("text:ContactPersonPhoneRequired");
    }

    /// <summary>A number without its country code, one that is no number and one longer than the column are refused.</summary>
    /// <param name="value">The value sent.</param>
    [Theory]
    [InlineData("010123456")]
    [InlineData("phone")]
    [InlineData("+374 10 123456                                              ")]
    public void Phone_WhenNotAnInternationalNumber_IsRefused(string value)
    {
        _validator.TestValidate(Valid with { Phone = value })
            .ShouldHaveValidationErrorFor(x => x.Phone)
            .WithErrorMessage("text:ContactPersonPhoneInvalid");
    }

    /// <summary>A missing email address is refused.</summary>
    /// <param name="value">The value sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Email_WhenMissing_IsRefused(string? value)
    {
        _validator.TestValidate(Valid with { Email = value! })
            .ShouldHaveValidationErrorFor(x => x.Email)
            .WithErrorMessage("text:ContactPersonEmailRequired");
    }

    /// <summary>Text that is no email address, or an address longer than the column, is refused.</summary>
    [Fact]
    public void Email_WhenMalformedOrTooLong_IsRefused()
    {
        var tooLong = new string('a', ContactPerson.EmailMaxLength) + "@example.com";

        foreach (var email in new[] { "not-an-email", tooLong })
        {
            _validator.TestValidate(Valid with { Email = email })
                .ShouldHaveValidationErrorFor(x => x.Email)
                .WithErrorMessage("text:ContactPersonEmailInvalid");
        }
    }
}
