namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>An image a virtual server can be rebuilt from.</summary>
/// <param name="Id">The platform's id for the image, sent back on a rebuild.</param>
/// <param name="Name">The name shown to the client.</param>
public sealed record VirtualServerImageDto(string Id, string Name);
