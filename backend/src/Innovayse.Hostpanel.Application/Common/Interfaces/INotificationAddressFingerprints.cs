using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Fingerprints of the addresses a client agreed to be messaged at. A consent keeps the fingerprint of the address it was
/// given for, and the dispatcher compares it with the fingerprint of the address the client has now, so a changed address
/// is never messaged on the strength of a consent given for the old one, whenever the change is noticed. A fingerprint
/// cannot be turned back into the address, and is not comparable across deployments.
/// </summary>
public interface INotificationAddressFingerprints
{
    /// <summary>The fingerprint of one address.</summary>
    /// <param name="kind">The kind of address.</param>
    /// <param name="address">The address, as the client's record holds it.</param>
    /// <returns>The same text for the same kind and address on every call, in every process of one deployment.</returns>
    public string Compute(NotificationAddressKind kind, string address);
}
