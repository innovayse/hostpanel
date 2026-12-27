using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;

namespace Innovayse.Hostpanel.Application.Auth.Commands.RecordSignIn;

/// <summary>Handles <see cref="RecordSignInCommand"/>: records the caller's sign-in where the sign-on provider owns the accounts.</summary>
public sealed class RecordSignInHandler
{
    /// <summary>Who is calling; the sign-in recorded is always the caller's own.</summary>
    private readonly ICurrentUserService _caller;

    /// <summary>Tells whether this deployment owns its accounts.</summary>
    private readonly IAuthModeProvider _authMode;

    /// <summary>Records the sign-in.</summary>
    private readonly SignOnSignInRecorder _recorder;

    /// <summary>Initializes the handler.</summary>
    /// <param name="caller">Who is calling.</param>
    /// <param name="authMode">Tells whether this deployment owns its accounts.</param>
    /// <param name="recorder">Records the sign-in.</param>
    public RecordSignInHandler(ICurrentUserService caller, IAuthModeProvider authMode, SignOnSignInRecorder recorder)
    {
        _caller = caller;
        _authMode = authMode;
        _recorder = recorder;
    }

    /// <summary>Records the sign-in; does nothing where the deployment owns its accounts, whose own sign-in records it.</summary>
    /// <param name="cmd">The command; it names no account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>UNAUTHORIZED</c> when the credential names no subject.</returns>
    public async Task<Result> HandleAsync(RecordSignInCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var subject = _caller.UserId;
        if (subject is null)
        {
            return Result.FailureCode(SharedErrorCodes.Unauthorized);
        }

        if (!_authMode.IsLocalMode)
        {
            await _recorder.RecordBestEffortAsync(subject, ct);
        }

        return Result.Success();
    }
}
