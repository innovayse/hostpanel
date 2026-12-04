using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>One product a licence vendor sells, as the plugin lists it, offered to staff when they set up a licence product.</summary>
/// <param name="Id">The vendor's product id.</param>
/// <param name="Name">The product's display name.</param>
/// <param name="Bindings">What a licence of the product can be bound to.</param>
public sealed record LicenceProductDto(string Id, string Name, IReadOnlyList<LicenceBindingType> Bindings);
