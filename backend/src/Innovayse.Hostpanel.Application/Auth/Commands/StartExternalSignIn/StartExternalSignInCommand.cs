using Innovayse.Hostpanel.Domain.Auth.Enums;

namespace Innovayse.Hostpanel.Application.Auth.Commands.StartExternalSignIn;

/// <summary>
/// Starts an external sign-in attempt with a sign-in plugin. Built by the controller from the route and the body, never
/// bound whole from a body, so an anonymous caller cannot ask for a link.
/// </summary>
/// <param name="ProviderKey">The provider key from the route.</param>
/// <param name="ReturnPath">The local path to return to, or <see langword="null"/>.</param>
/// <param name="Purpose">Sign in (anonymous) or link to the signed-in caller's account.</param>
public sealed record StartExternalSignInCommand(string? ProviderKey, string? ReturnPath, ExternalSignInPurpose Purpose);
