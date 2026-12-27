using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Auth;

/// <summary>
/// Integration tests for the recorded sign-ins of people a sign-on provider owns, against a real PostgreSQL container: the
/// upsert is what is worth checking, and only the database enforces it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class SignOnHistoryTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A later sign-in replaces the recorded one, an older one changes nothing, an unknown person has no entry.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RecordAsync_KeepsTheLatestSignInPerPersonAsync()
    {
        using var scope = factory.Services.CreateScope();
        var history = scope.ServiceProvider.GetRequiredService<ISignOnHistory>();
        var subject = $"sub-{Guid.NewGuid()}";
        var first = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero);
        var later = first.AddDays(2);

        await history.RecordAsync(subject, first, CancellationToken.None);
        await history.RecordAsync(subject, later, CancellationToken.None);
        await history.RecordAsync(subject, first, CancellationToken.None);
        var found = await history.GetLastSignInsAsync([subject, "sub-never-seen"], CancellationToken.None);

        found.Should().ContainSingle().Which.Value.Should().Be(later);
    }
}
