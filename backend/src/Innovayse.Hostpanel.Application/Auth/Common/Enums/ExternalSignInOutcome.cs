namespace Innovayse.Hostpanel.Application.Auth.Common.Enums;

/// <summary>How a completed external sign-in ended. Serialized by name.</summary>
public enum ExternalSignInOutcome
{
    /// <summary>The session is issued.</summary>
    SignedIn = 0,

    /// <summary>The account has a second factor; the pending token must be presented with the code.</summary>
    TwoFactorRequired = 1,

    /// <summary>The identity was linked to the signed-in account that started the attempt.</summary>
    Linked = 2,
}
