namespace Innovayse.Hostpanel.Domain.Clients;

/// <summary>
/// A person to reach, by name, phone and email: a domain's administrative, technical or financial contact, or the payer of an
/// order. The person need not hold an account.
/// </summary>
/// <param name="FirstName">The person's first name.</param>
/// <param name="LastName">The person's last name.</param>
/// <param name="Phone">The phone number in E.164 form; <see langword="null"/> when none is known.</param>
/// <param name="Email">The person's email address.</param>
public sealed record ContactPerson(string FirstName, string LastName, string? Phone, string Email)
{
    /// <summary>Longest first name, and longest last name, the columns hold.</summary>
    public const int NameMaxLength = 100;

    /// <summary>Longest phone number the columns hold.</summary>
    public const int PhoneMaxLength = 50;

    /// <summary>Longest email address the columns hold.</summary>
    public const int EmailMaxLength = 256;
}
