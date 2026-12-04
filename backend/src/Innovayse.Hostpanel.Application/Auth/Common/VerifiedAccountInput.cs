namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>What the host knows about the account an external sign-in registers.</summary>
/// <param name="Email">The provider-verified email.</param>
/// <param name="FirstName">Given name, or <see langword="null"/>.</param>
/// <param name="LastName">Family name, or <see langword="null"/>.</param>
public sealed record VerifiedAccountInput(string Email, string? FirstName, string? LastName);
