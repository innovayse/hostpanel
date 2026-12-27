using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>An in-memory <see cref="ISignOnHistory"/> for tests of the sign-on adapters that run without a database.</summary>
public sealed class FakeSignOnHistory : ISignOnHistory
{
    /// <summary>The recorded sign-ins by subject.</summary>
    private readonly Dictionary<string, DateTimeOffset> _signIns = [];

    /// <inheritdoc />
    public Task RecordAsync(string subject, DateTimeOffset signedInAt, CancellationToken ct)
    {
        _signIns[subject] = signedInAt;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, DateTimeOffset>> GetLastSignInsAsync(
        IReadOnlyCollection<string> subjects, CancellationToken ct)
    {
        IReadOnlyDictionary<string, DateTimeOffset> found =
            _signIns.Where(x => subjects.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value);
        return Task.FromResult(found);
    }
}
