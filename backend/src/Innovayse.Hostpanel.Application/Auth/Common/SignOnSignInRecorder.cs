using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>
/// Records the sign-in of a browser session opened through the sign-on provider. Called once, when the session is
/// established, never on the requests made inside it.
/// </summary>
public sealed class SignOnSignInRecorder
{
    /// <summary>Where the sign-in times are kept.</summary>
    private readonly ISignOnHistory _history;

    /// <summary>Tells the moment of the sign-in.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<SignOnSignInRecorder> _logger;

    /// <summary>Initializes the recorder.</summary>
    /// <param name="history">Where the sign-in times are kept.</param>
    /// <param name="clock">Tells the moment of the sign-in.</param>
    /// <param name="logger">Structured logger.</param>
    public SignOnSignInRecorder(ISignOnHistory history, IClock clock, ILogger<SignOnSignInRecorder> logger)
    {
        _history = history;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Records that the person signed in now. A failure is logged and never ends the sign-in; only the failure's type is
    /// logged, so no personal data reaches the log. Cancellation of <paramref name="ct"/> still propagates.
    /// </summary>
    /// <param name="subject">The person's subject id, from the validated token; nothing is recorded without one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the sign-in was recorded or the failure logged.</returns>
    public async Task RecordBestEffortAsync(string? subject, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return;
        }

        try
        {
            await _history.RecordAsync(subject, _clock.UtcNow, ct);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            _logger.LogWarning("Recording the sign-in failed ({ExceptionType}); the sign-in continues.", ex.GetType().Name);
        }
    }
}
