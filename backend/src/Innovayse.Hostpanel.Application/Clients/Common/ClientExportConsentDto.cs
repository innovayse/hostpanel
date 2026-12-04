using Innovayse.Hostpanel.Application.Clients.Common.Enums;

namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>
/// One consent the client has given or withheld, as the <c>consentHistory</c> section of a client data
/// export lists it. Only the current choice is held, with when it was last given and last withdrawn; earlier changes
/// are not recorded.
/// </summary>
/// <param name="Purpose">What the consent is for.</param>
/// <param name="Granted">Whether the client agreed.</param>
/// <param name="GrantedAt">When the client last agreed (UTC), or <see langword="null"/> when not recorded.</param>
/// <param name="RevokedAt">When the client last withdrew (UTC), or <see langword="null"/> when not recorded.</param>
/// <param name="AddressChangedAt">
/// When the consent was withdrawn because the address it covered changed (UTC), or <see langword="null"/>.
/// </param>
public sealed record ClientExportConsentDto(
    ConsentPurpose Purpose,
    bool Granted,
    DateTimeOffset? GrantedAt = null,
    DateTimeOffset? RevokedAt = null,
    DateTimeOffset? AddressChangedAt = null);
