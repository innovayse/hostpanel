using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Notifications.Commands.ResendEmailLog;

/// <summary>
/// Sends a failed logged email again. The original row is kept as history; the new attempt writes a log row of its own,
/// so the outcome of the resend is visible beside the failure it recovers from.
/// </summary>
public sealed class ResendEmailLogHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The mail relay this platform does not own.</summary>
    private readonly IEmailSender _emailSender;

    /// <summary>Records a resend that the relay refused again.</summary>
    private readonly ILogger<ResendEmailLogHandler> _logger;

    /// <summary>The source of the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>How long a claim is trusted to still be in flight.</summary>
    private readonly IOptions<NotificationOptions> _options;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="emailSender">The mail relay this platform does not own.</param>
    /// <param name="logger">Records a resend that the relay refused again.</param>
    /// <param name="clock">The source of the current moment.</param>
    /// <param name="options">How long a claim is trusted to still be in flight.</param>
    public ResendEmailLogHandler(
        IHostpanelDbContext context,
        IEmailSender emailSender,
        ILogger<ResendEmailLogHandler> logger,
        IClock clock,
        IOptions<NotificationOptions> options)
    {
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
        _clock = clock;
        _options = options;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The id of the failed entry.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success with the id of the new log row (successful or failed, as the relay answered);
    /// <c>EMAIL_LOG_NOT_FOUND</c> when the id names no entry; <c>EMAIL_ALREADY_DELIVERED</c> when the entry was delivered
    /// or is still being sent, so a resend would mail the recipient twice.
    /// </returns>
    public async Task<Result<int>> HandleAsync(ResendEmailLogCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var log = await _context.EmailLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == cmd.Id, ct);
        if (log is null)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.EMAIL_LOG_NOT_FOUND);
        }

        if (!log.MayResend(_clock.UtcNow, _options.Value.DeliveryClaimLease))
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.EMAIL_ALREADY_DELIVERED);
        }

        var sent = await _emailSender.SendAsync(new EmailMessage(log.To, log.Subject, log.Body), ct);
        if (!sent.Delivered)
        {
            _logger.LogWarning("Resend of email log {EmailLogId} was not delivered: {Failure}", log.Id, sent.Failure);
        }

        var attempt = EmailLog.Create(log.To, log.Subject, log.Body, sent.Failure, _clock.UtcNow);
        _context.EmailLogs.Add(attempt);
        await _context.SaveChangesAsync(ct);

        return Result<int>.Success(attempt.Id);
    }
}
