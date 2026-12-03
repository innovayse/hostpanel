namespace Innovayse.Hostpanel.Domain.Auth.Enums;

/// <summary>
/// What a pending external sign-in attempt was started for. Stored by name, so the member names are the persisted values
/// and must not be renamed.
/// </summary>
public enum ExternalSignInPurpose
{
    /// <summary>An anonymous visitor signs in (or, where the operator allows it, registers) with the provider.</summary>
    SignIn = 0,

    /// <summary>A signed-in user links the provider's identity to their own account.</summary>
    Link = 1,
}
