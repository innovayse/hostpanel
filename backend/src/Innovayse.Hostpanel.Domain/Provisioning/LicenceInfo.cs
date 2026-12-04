using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// A licence as the vendor reports it. The licence key is a secret the host never reads, stores or returns, so it has no member here.
/// </summary>
/// <param name="ProvisioningRef">The vendor's reference for the licence, which every later call names.</param>
/// <param name="ProductId">The vendor's product the licence is for.</param>
/// <param name="Binding">The IP address or host name the licence is bound to, normalised.</param>
/// <param name="BindingType">Whether <paramref name="Binding"/> is an address or a host name.</param>
/// <param name="State">The state the vendor reports.</param>
/// <param name="ExpiresAt">When the licence ends, or <see langword="null"/> when the vendor reports no end.</param>
public sealed record LicenceInfo(
    string ProvisioningRef,
    string ProductId,
    string Binding,
    LicenceBindingType BindingType,
    LicenceState State,
    DateTimeOffset? ExpiresAt);
