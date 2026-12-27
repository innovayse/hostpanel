namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// When each person last signed in to this product through the sign-on provider. The provider tracks sign-ins to itself and
/// not to any one product it serves, so a deployment that does not own its accounts records its own, keyed by subject.
/// </summary>
public interface ISignOnHistory
{
    /// <summary>Records a sign-in. A moment older than the recorded one changes nothing.</summary>
    /// <param name="subject">The person's subject id.</param>
    /// <param name="signedInAt">When the person signed in, UTC.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the sign-in is stored.</returns>
    public Task RecordAsync(string subject, DateTimeOffset signedInAt, CancellationToken ct);

    /// <summary>Reads the last recorded sign-in of each of the given people.</summary>
    /// <param name="subjects">The subject ids to look up.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The last sign-in by subject; a person with none recorded has no entry.</returns>
    public Task<IReadOnlyDictionary<string, DateTimeOffset>> GetLastSignInsAsync(
        IReadOnlyCollection<string> subjects, CancellationToken ct);
}
