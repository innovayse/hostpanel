namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Tells the client portal that the public catalogue changed, so it stops serving what it cached.
/// </summary>
public interface ICatalogVersionStamp
{
    /// <summary>
    /// Raises the catalogue version. Never fails the caller: the change is already saved, and the portal's
    /// cache lifetime still bounds how long an old answer is served.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the version is raised or the failure is logged.</returns>
    public Task RaiseAsync(CancellationToken ct);
}
