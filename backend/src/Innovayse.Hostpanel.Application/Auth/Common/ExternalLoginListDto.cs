namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The caller's linked external identities and whether the account has a password.</summary>
/// <param name="HasPassword">Whether the account can sign in with a password.</param>
/// <param name="Logins">The linked identities, ordered by provider key.</param>
public sealed record ExternalLoginListDto(bool HasPassword, IReadOnlyList<ExternalLoginDto> Logins);
