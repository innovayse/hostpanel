namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>One external identity linked to the caller's account.</summary>
/// <param name="ProviderKey">The provider key.</param>
/// <param name="DisplayName">The provider's name, or the key when its plugin is no longer usable.</param>
/// <param name="Email">The email the provider gave when it was linked, or <see langword="null"/>.</param>
/// <param name="LinkedAt">When it was linked.</param>
public sealed record ExternalLoginDto(string ProviderKey, string DisplayName, string? Email, DateTimeOffset LinkedAt);
