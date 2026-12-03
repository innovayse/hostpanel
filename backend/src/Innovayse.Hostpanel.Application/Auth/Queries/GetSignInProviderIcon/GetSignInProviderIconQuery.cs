namespace Innovayse.Hostpanel.Application.Auth.Queries.GetSignInProviderIcon;

/// <summary>Reads the icon of a usable sign-in provider. Anonymous, like the provider list.</summary>
/// <param name="ProviderKey">The provider key from the route.</param>
public sealed record GetSignInProviderIconQuery(string ProviderKey);
