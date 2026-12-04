using Hostpanel.Sdk.Plugins.SignIn;
using Innovayse.Hostpanel.Application.Auth.Commands.CompleteExternalSignIn;
using Innovayse.Hostpanel.Application.Auth.Commands.StartExternalSignIn;
using Innovayse.Hostpanel.Application.Auth.Commands.UnlinkExternalLogin;
using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Auth;
using Innovayse.Hostpanel.Domain.Auth.Enums;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Auth;

/// <summary>
/// External sign-in through a sign-in plugin: a state is used once, only by the browser that started it and only within
/// its lifetime; an unverified email never reaches an existing account; an identity linked to one account cannot be
/// linked to another; and the last way to sign in cannot be unlinked. The handlers run against the real database with a
/// fake plugin in place of the resolver.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ExternalSignInTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The fake plugin every handler in a test sees.</summary>
    private readonly FakeSignInPlugin _plugin = new();

    /// <summary>A state completed once is refused the second time, and the plugin is not called again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ReusedState_IsRefusedAsync()
    {
        _plugin.Identity = new ExternalIdentity(Subject(), null, false, null, null);
        var (state, binding) = await StartAsync(ExternalSignInPurpose.SignIn, caller: null);

        await CompleteAsync(state, binding);
        var second = await CompleteAsync(state, binding);

        second.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        _plugin.Completions.Should().Be(1);
    }

    /// <summary>A callback presented with another browser's binding secret is refused before the plugin is called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task WrongBindingCookie_IsRefusedAsync()
    {
        var (state, _) = await StartAsync(ExternalSignInPurpose.SignIn, caller: null);

        var outcome = await CompleteAsync(state, ExternalSignInSecrets.NewValue());

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        _plugin.Completions.Should().Be(0);
    }

    /// <summary>A callback after the attempt's lifetime is refused before the plugin is called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ExpiredAttempt_IsRefusedAsync()
    {
        var (state, binding) = await StartAsync(ExternalSignInPurpose.SignIn, caller: null);
        var later = new ManualTimeProvider(TimeProvider.System.GetUtcNow() + ExternalSignInAttempt.Lifetime + TimeSpan.FromMinutes(1));

        var outcome = await CompleteAsync(state, binding, later);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        _plugin.Completions.Should().Be(0);
    }

    /// <summary>
    /// An identity whose email matches an account but is not verified by the provider is not linked, even with the
    /// operator's email-link switch on.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task UnverifiedEmail_DoesNotLinkAsync()
    {
        var email = $"external-{Guid.NewGuid():N}@example.com";
        await CreateAccountAsync(email);
        var subject = Subject();
        _plugin.Identity = new ExternalIdentity(subject, email, false, null, null);
        await SetEmailLinkAsync(SignInSettingKeys.On);
        try
        {
            var (state, binding) = await StartAsync(ExternalSignInPurpose.SignIn, caller: null);

            var outcome = await CompleteAsync(state, binding);

            outcome.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            (await db.ExternalLogins.AnyAsync(l => l.Subject == subject)).Should().BeFalse();
        }
        finally
        {
            await SetEmailLinkAsync(SignInSettingKeys.Off);
        }
    }

    /// <summary>Linking an identity that is already linked to another account is refused, and the link stays where it was.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task LinkingSubjectLinkedElsewhere_IsRefusedAsync()
    {
        var owner = await CreateAccountAsync($"owner-{Guid.NewGuid():N}@example.com");
        var other = await CreateAccountAsync($"other-{Guid.NewGuid():N}@example.com");
        var subject = Subject();
        await AddLinkAsync(owner, subject);
        _plugin.Identity = new ExternalIdentity(subject, null, false, null, null);
        var (state, binding) = await StartAsync(ExternalSignInPurpose.Link, new FixedUser(other));

        var outcome = await CompleteAsync(state, binding);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_LOGIN_ALREADY_LINKED);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.ExternalLogins.SingleAsync(l => l.Subject == subject)).UserId.Should().Be(owner);
    }

    /// <summary>The only linked identity of an account without a password cannot be unlinked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task UnlinkingLastWayToSignIn_IsRefusedAsync()
    {
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            userId = await scope.ServiceProvider.GetRequiredService<IExternalSignInAccounts>()
                .CreateWithVerifiedEmailAsync(new VerifiedAccountInput($"nopassword-{Guid.NewGuid():N}@example.com", null, null), CancellationToken.None);
        }

        await AddLinkAsync(userId, Subject());

        using var handlerScope = factory.Services.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<UnlinkExternalLoginHandler>(
            handlerScope.ServiceProvider, (ICurrentUserService)new FixedUser(userId));
        var outcome = await handler.HandleAsync(new UnlinkExternalLoginCommand(FakeSignInPlugin.Key), CancellationToken.None);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.EXTERNAL_LOGIN_LAST_METHOD_CONFLICT);
    }

    /// <summary>A fresh subject, so tests never meet each other's links.</summary>
    /// <returns>The subject.</returns>
    private static string Subject() => $"subject-{Guid.NewGuid():N}";

    /// <summary>Starts an attempt through the real handler with the fake plugin.</summary>
    /// <param name="purpose">Sign in or link.</param>
    /// <param name="caller">The signed-in caller for a link, or <see langword="null"/>.</param>
    /// <returns>The state the plugin was given and the binding secret.</returns>
    private async Task<(string State, string Binding)> StartAsync(ExternalSignInPurpose purpose, ICurrentUserService? caller)
    {
        using var scope = factory.Services.CreateScope();
        var args = new List<object> { (ISignInPluginResolver)new FakeSignInPluginResolver(_plugin) };
        if (caller is not null)
        {
            args.Add(caller);
        }

        var handler = ActivatorUtilities.CreateInstance<StartExternalSignInHandler>(scope.ServiceProvider, [.. args]);
        var started = await handler.HandleAsync(
            new StartExternalSignInCommand(FakeSignInPlugin.Key, null, purpose), CancellationToken.None);
        started.IsSuccess.Should().BeTrue();
        _plugin.LastState.Should().NotBeNull();
        return (_plugin.LastState ?? string.Empty, started.Value?.BindingToken ?? string.Empty);
    }

    /// <summary>Completes an attempt through the real handler with the fake plugin.</summary>
    /// <param name="state">The state.</param>
    /// <param name="binding">The binding secret presented.</param>
    /// <param name="time">The clock, or <see langword="null"/> for the host's.</param>
    /// <returns>The outcome.</returns>
    private async Task<Result<ExternalSignInCompletedDto>> CompleteAsync(string state, string binding, TimeProvider? time = null)
    {
        using var scope = factory.Services.CreateScope();
        var args = new List<object> { (ISignInPluginResolver)new FakeSignInPluginResolver(_plugin) };
        if (time is not null)
        {
            args.Add(time);
        }

        var handler = ActivatorUtilities.CreateInstance<CompleteExternalSignInHandler>(scope.ServiceProvider, [.. args]);
        var parameters = new Dictionary<string, string> { ["state"] = state, ["code"] = "test-code" };
        return await handler.HandleAsync(
            new CompleteExternalSignInCommand(FakeSignInPlugin.Key, parameters, binding), CancellationToken.None);
    }

    /// <summary>Creates a local account with a password.</summary>
    /// <param name="email">The account's email.</param>
    /// <returns>The account id.</returns>
    private async Task<string> CreateAccountAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUserService>()
            .CreateAsync(new CreateUserInput(email, "Password123!", "Jane", "Doe"), CancellationToken.None);
    }

    /// <summary>Links an identity of the fake provider to an account directly.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="subject">The subject.</param>
    /// <returns>A task that completes when the link is saved.</returns>
    private async Task AddLinkAsync(string userId, string subject)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        db.ExternalLogins.Add(ExternalLogin.Link(userId, FakeSignInPlugin.Key, subject, null, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Sets the operator's email-link switch.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>A task that completes when the setting is saved.</returns>
    private async Task SetEmailLinkAsync(string value)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var setting = await db.Settings.FirstOrDefaultAsync(s => s.Key == SignInSettingKeys.AllowEmailLink);
        if (setting is null)
        {
            db.Settings.Add(Setting.Create(SignInSettingKeys.AllowEmailLink, value, null));
        }
        else
        {
            setting.UpdateValue(value);
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }
}
