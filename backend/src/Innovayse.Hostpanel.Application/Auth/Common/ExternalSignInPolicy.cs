namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The operator's two switches for mapping a provider-verified external identity to an account.</summary>
/// <param name="AllowEmailLink">Whether an identity links to the existing account that has its verified email.</param>
/// <param name="AllowRegistration">Whether an identity with no matching account creates one.</param>
public sealed record ExternalSignInPolicy(bool AllowEmailLink, bool AllowRegistration);
