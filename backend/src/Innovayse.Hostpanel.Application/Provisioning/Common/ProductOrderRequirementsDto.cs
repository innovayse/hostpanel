namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>What an order for a product must carry beyond the product and its billing cycle, as its platform asks for it.</summary>
/// <param name="SshKeyRequired">Whether the platform creates a server only with an SSH public key, so the order screen asks for one and the order is refused without it.</param>
public sealed record ProductOrderRequirementsDto(bool SshKeyRequired);
