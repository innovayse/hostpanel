using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebuildMyServer;

/// <summary>
/// Command for a signed-in client to reinstall one of their own virtual servers from an image. It erases the server's disk and
/// answers a new root password once.
/// </summary>
/// <remarks>
/// Carries a service id but no client id. Which account the service must belong to is resolved inside the handler from the
/// credential, so the scoping cannot be separated from the message the way an id in the body can.
/// </remarks>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
/// <param name="ImageId">The id of the image to install; it must be one the platform lists for the server.</param>
public sealed record RebuildMyServerCommand(int ServiceId, string ImageId) : ICallerScopedServiceMessage;
