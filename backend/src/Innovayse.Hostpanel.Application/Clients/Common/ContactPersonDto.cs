namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>
/// A person to reach, by name, phone and email: a domain's administrative, technical or financial contact, or the payer of an
/// order. Sent and answered in the same shape.
/// </summary>
/// <param name="FirstName">The person's first name.</param>
/// <param name="LastName">The person's last name.</param>
/// <param name="Phone">
/// The phone number with its country code; required when it is sent, stored in E.164 form. <see langword="null"/> only in an
/// answer, for a payer taken from an account that has no number.
/// </param>
/// <param name="Email">The person's email address.</param>
public sealed record ContactPersonDto(string FirstName, string LastName, string? Phone, string Email);
