using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>A licence as shown to staff and to the client who owns it. It never carries the licence key.</summary>
/// <param name="ProductId">The vendor's product the licence is for.</param>
/// <param name="Binding">The IP address or host name the licence is bound to.</param>
/// <param name="BindingKind">Whether the binding is an address or a host name.</param>
/// <param name="Status">The state the vendor reports.</param>
/// <param name="ExpiresAt">When the licence ends, or <see langword="null"/> when the vendor reports no end.</param>
public sealed record LicenceDto(
    string ProductId, string Binding, LicenceBindingType BindingKind, LicenceState Status, DateTimeOffset? ExpiresAt);
