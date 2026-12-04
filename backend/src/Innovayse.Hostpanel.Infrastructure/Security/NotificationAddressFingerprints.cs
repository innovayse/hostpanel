using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Infrastructure.Security;

/// <summary>
/// <see cref="INotificationAddressFingerprints"/> as a keyed hash: the HMAC-SHA256 of the kind and the normalized address,
/// under a key derived with HKDF-SHA256 from the host's encryption key and the purpose label <see cref="Purpose"/>, the
/// same scheme as the plugin references. Keyed, so a leaked consent table cannot be checked against a guessed phone
/// number or mailbox; derived, so no new secret is added to a deployment. Rotating the encryption key changes every
/// fingerprint, which withdraws every channel consent until the client opts in again: the safe direction.
/// </summary>
public sealed class NotificationAddressFingerprints : INotificationAddressFingerprints
{
    /// <summary>Purpose label of the derived key; a change of derivation is a new label.</summary>
    public const string Purpose = "innovayse-hostpanel-notification-address-v1";

    /// <summary>The derived key, 32 bytes.</summary>
    private readonly byte[] _key;

    /// <summary>Initializes a new instance of the <see cref="NotificationAddressFingerprints"/> class.</summary>
    /// <param name="base64EncryptionKey">The host's Base64 encryption key, which the derived key comes from.</param>
    public NotificationAddressFingerprints(string base64EncryptionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(base64EncryptionKey);

        _key = HKDF.DeriveKey(
            HashAlgorithmName.SHA256, Convert.FromBase64String(base64EncryptionKey), 32, salt: null, info: Encoding.UTF8.GetBytes(Purpose));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The input is <c>kind LF address</c>, the address trimmed and, for an e-mail address, lower-cased: a mailbox does not
    /// change when only the case of its address does, while any other edit is a new address.
    /// </remarks>
    public string Compute(NotificationAddressKind kind, string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        var normalized = kind == NotificationAddressKind.Email ? address.Trim().ToLowerInvariant() : address.Trim();
        var hash = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{kind}\n{normalized}"));
        return Base64Url.EncodeToString(hash);
    }
}
