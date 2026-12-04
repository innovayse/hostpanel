namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>One external sign-in provider offered on the login page.</summary>
/// <param name="ProviderKey">The provider key the start and link routes take.</param>
/// <param name="DisplayName">The name shown on the button.</param>
/// <param name="IconUrl">The relative address of the provider's icon, or <see langword="null"/> when it ships none.</param>
public sealed record SignInProviderDto(string ProviderKey, string DisplayName, string? IconUrl);
