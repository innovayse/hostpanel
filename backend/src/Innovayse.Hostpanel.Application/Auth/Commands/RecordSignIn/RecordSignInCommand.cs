namespace Innovayse.Hostpanel.Application.Auth.Commands.RecordSignIn;

/// <summary>
/// Tells the product the caller has just signed in through the sign-on provider. Sent once by a front end that runs the
/// code exchange itself, such as the client portal's server. Carries nothing: the account is the caller, read from the
/// credential by the handler.
/// </summary>
public sealed record RecordSignInCommand;
