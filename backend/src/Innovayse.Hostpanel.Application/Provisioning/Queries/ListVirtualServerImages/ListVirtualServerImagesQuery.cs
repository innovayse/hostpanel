namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerImages;

/// <summary>Lists the images a virtual server platform offers, so an admin can choose them when setting up a product instead of typing a name.</summary>
/// <param name="ServerId">The platform server whose images are listed. Overlaid from the route.</param>
public sealed record ListVirtualServerImagesQuery(int ServerId);
