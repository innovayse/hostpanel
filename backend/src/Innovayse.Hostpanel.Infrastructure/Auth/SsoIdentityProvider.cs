using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>
/// Reads people from the sign-on provider, which owns them.
///
/// <para>
/// Creates nothing and caches nothing. This product stores no person records in single sign-on mode,
/// so there is no local copy to write and none to go stale, which is the failure the
/// arrangement it replaces had: a shadow row written once at first sign-in and never
/// updated again.
/// </para>
/// </summary>
public sealed class SsoIdentityProvider : IIdentityProvider
{
    /// <summary>The sign-on provider's service API, where every person lookup goes.</summary>
    private readonly SsoServiceClient _sso;

    /// <summary>When each person last signed in to this product, which the provider does not know.</summary>
    private readonly ISignOnHistory _history;

    /// <summary>Initializes a new instance of the <see cref="SsoIdentityProvider"/> class.</summary>
    /// <param name="sso">The sign-on provider's service API, where every person lookup goes.</param>
    /// <param name="history">When each person last signed in to this product.</param>
    public SsoIdentityProvider(SsoServiceClient sso, ISignOnHistory history)
    {
        _sso = sso;
        _history = history;
    }

    /// <inheritdoc/>
    public async Task<IdentityAccount?> FindBySubjectAsync(string subject, CancellationToken ct) =>
        await WithLastSignInAsync(Map(await _sso.GetByIdAsync(subject, ct)), ct);

    /// <inheritdoc/>
    public async Task<IdentityAccount?> FindByEmailAsync(string email, CancellationToken ct) =>
        await WithLastSignInAsync(Map(await _sso.GetByEmailAsync(email, ct)), ct);

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, IdentityAccount>> GetAccountsBySubjectsAsync(
        IEnumerable<string> subjects, CancellationToken ct)
    {
        var accounts = await _sso.GetBatchAsync(subjects.Distinct().ToList(), ct);
        var signIns = await _history.GetLastSignInsAsync(accounts.Keys.ToList(), ct);
        return accounts.ToDictionary(
            kv => kv.Key, kv => Map(kv.Value)! with { LastLoginAt = LastSignInOf(signIns, kv.Key) });
    }

    /// <inheritdoc/>
    public async Task<PaginatedList<IdentityAccount>> ListAsync(IdentityAccountListQuery query, CancellationToken ct)
    {
        var page = await _sso.ListAsync(query, ct);
        var accounts = page.Items.Select(a => Map(a)!).ToList();
        var signIns = await _history.GetLastSignInsAsync(accounts.Select(a => a.Subject).ToList(), ct);
        return new PaginatedList<IdentityAccount>(
            accounts.Select(a => a with { LastLoginAt = LastSignInOf(signIns, a.Subject) }).ToList(),
            page.TotalCount,
            page.PageNumber,
            page.PageSize);
    }

    /// <summary>Reads one person's entry of the looked-up sign-ins.</summary>
    /// <param name="signIns">The recorded sign-ins by subject.</param>
    /// <param name="subject">The person asked about.</param>
    /// <returns>The last sign-in, or null when none is recorded.</returns>
    private static DateTimeOffset? LastSignInOf(IReadOnlyDictionary<string, DateTimeOffset> signIns, string subject) =>
        signIns.TryGetValue(subject, out var moment) ? moment : null;

    /// <summary>Adds the recorded last sign-in to one account.</summary>
    /// <param name="account">The account the provider answered with, or null when it knows none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account with its last sign-in, or null when <paramref name="account"/> is null.</returns>
    private async Task<IdentityAccount?> WithLastSignInAsync(IdentityAccount? account, CancellationToken ct)
    {
        if (account is null)
        {
            return null;
        }

        var signIns = await _history.GetLastSignInsAsync([account.Subject], ct);
        return account with { LastLoginAt = LastSignInOf(signIns, account.Subject) };
    }

    // Language is left at its default null on purpose. Where the sign-on provider owns the person it
    // owns their language too, and hostpanel's service view of an external sign-on provider account does not carry
    // one, so there is nothing here to answer with, and answering "English" would be a
    // guess dressed up as a stored preference.

    /// <summary>Projects an external sign-on provider account onto the provider-neutral <see cref="IdentityAccount"/>.</summary>
    /// <param name="account">The account the sign-on provider returned, or null when it knows none.</param>
    /// <returns>The projected account, or null when <paramref name="account"/> is null.</returns>
    private static IdentityAccount? Map(SsoAccount? account) =>
        account is null ? null : new IdentityAccount(
            account.Subject, account.Email, account.FirstName, account.LastName, account.TwoFactorEnabled);
}
