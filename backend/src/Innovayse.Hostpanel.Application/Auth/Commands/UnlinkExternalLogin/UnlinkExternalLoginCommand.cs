namespace Innovayse.Hostpanel.Application.Auth.Commands.UnlinkExternalLogin;

/// <summary>Unlinks the caller's identity of one provider.</summary>
/// <param name="ProviderKey">The provider key from the route.</param>
public sealed record UnlinkExternalLoginCommand(string ProviderKey);
