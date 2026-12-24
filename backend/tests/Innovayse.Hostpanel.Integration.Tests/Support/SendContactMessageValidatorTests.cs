using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Application.Support.Commands.SendContactMessage;
using Innovayse.Hostpanel.Integration.Tests.Shared;

namespace Innovayse.Hostpanel.Integration.Tests.Support;

/// <summary>
/// Pins which sentence <see cref="SendContactMessageValidator"/> asks for on each required field of the contact form, and
/// on the privacy-policy consent, and that an empty form is refused on every required field at once. Runs without a database.
/// </summary>
public sealed class SendContactMessageValidatorTests
{
    /// <summary>Answers each message key with a marked copy of the key, so no resource file is needed.</summary>
    private static readonly EchoLocalizer<ApplicationValidationMessages> Localizer = new();

    /// <summary>The validator under test.</summary>
    private static readonly SendContactMessageValidator Validator = new(Localizer);

    /// <summary>A complete submission passes.</summary>
    [Fact]
    public void CompleteSubmission_Passes()
    {
        Validator.Validate(Valid()).IsValid.Should().BeTrue();
    }

    /// <summary>A missing or blank service is refused under its own field.</summary>
    /// <param name="service">The service value sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyService_IsRefusedUnderItsField(string? service)
    {
        var result = Validator.Validate(Valid() with { Service = service });

        result.Errors.Should().Contain(e => e.PropertyName == nameof(SendContactMessageCommand.Service));
        result.Errors.Should().OnlyContain(e => e.PropertyName == nameof(SendContactMessageCommand.Service));
    }

    /// <summary>An unticked privacy-policy box is refused under its own field with its own sentence.</summary>
    [Fact]
    public void MissingConsent_IsRefusedUnderItsField()
    {
        var result = Validator.Validate(Valid() with { Consent = false });

        result.Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(SendContactMessageCommand.Consent));
        result.Errors[0].ErrorMessage.Should().Contain("ContactConsentRequired");
    }

    /// <summary>An empty form is refused on name, email, service, message and consent in one go.</summary>
    [Fact]
    public void EmptyForm_IsRefusedOnEveryRequiredField()
    {
        var result = Validator.Validate(new SendContactMessageCommand(string.Empty, string.Empty, null, null, string.Empty, false, null));

        result.Errors.Select(e => e.PropertyName).Distinct().Should().BeEquivalentTo(
            nameof(SendContactMessageCommand.Name),
            nameof(SendContactMessageCommand.Email),
            nameof(SendContactMessageCommand.Service),
            nameof(SendContactMessageCommand.Message),
            nameof(SendContactMessageCommand.Consent));
    }

    /// <summary>Builds a command every rule accepts.</summary>
    /// <returns>A valid command.</returns>
    private static SendContactMessageCommand Valid()
    {
        return new SendContactMessageCommand("Jane Visitor", "jane@example.com", null, "support", "I would like a quote.", true, null);
    }
}
