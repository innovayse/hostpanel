namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The answer of an unlink.</summary>
/// <param name="ProviderKey">The provider whose identity was unlinked.</param>
public sealed record ExternalLoginUnlinkedDto(string ProviderKey);
