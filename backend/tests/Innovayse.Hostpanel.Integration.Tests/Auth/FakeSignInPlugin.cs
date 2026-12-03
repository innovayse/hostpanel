using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.SignIn;

namespace Innovayse.Hostpanel.Integration.Tests.Auth;

/// <summary>A sign-in plugin that answers a set identity and remembers the state it was given and how often it completed.</summary>
public sealed class FakeSignInPlugin : ISignInPlugin
{
    /// <summary>The provider key the tests use.</summary>
    public const string Key = "testprov";

    /// <summary>Gets or sets the identity the next completion answers.</summary>
    public ExternalIdentity Identity { get; set; } = new("subject-1", null, false, null, null);

    /// <summary>Gets the state of the last challenge.</summary>
    public string? LastState { get; private set; }

    /// <summary>Gets how many times <see cref="CompleteAsync"/> ran.</summary>
    public int Completions { get; private set; }

    /// <inheritdoc/>
    public string ProviderKey => Key;

    /// <inheritdoc/>
    public bool IsConfigured => true;

    /// <inheritdoc/>
    public Task<SignInChallenge> CreateChallengeAsync(SignInChallengeContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        LastState = context.State;
        return Task.FromResult(new SignInChallenge(
            new Uri("https://idp.example.test/authorize?state=" + Uri.EscapeDataString(context.State)), SignInResponseMode.Query));
    }

    /// <inheritdoc/>
    public Task<SignInResult> CompleteAsync(SignInCallbackContext context, CancellationToken ct)
    {
        Completions++;
        return Task.FromResult(SignInResult.Succeeded(Identity));
    }
}
