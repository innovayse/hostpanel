using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.TestNotificationChannel;

/// <summary>
/// Handles <see cref="TestNotificationChannelCommand"/>: sends a <c>channel.test</c> staff message in the channel's
/// language and answers what the channel said. Each test has its own event id, so a channel's idempotency never swallows
/// a second test. A plugin fault is answered as <c>Unavailable</c>; only its exception type is logged.
/// </summary>
public sealed class TestNotificationChannelHandler
{
    /// <summary>How long the channel may take; the admin is waiting.</summary>
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The data context the channel's language is read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds and activates the channel plugins.</summary>
    private readonly INotificationChannelResolver _channels;

    /// <summary>The clock.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<TestNotificationChannelHandler> _logger;

    /// <summary>Initializes a new instance of the <see cref="TestNotificationChannelHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="channels">Finds and activates the channel plugins.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">Structured logger.</param>
    public TestNotificationChannelHandler(
        IHostpanelDbContext context,
        INotificationChannelResolver channels,
        IClock clock,
        ILogger<TestNotificationChannelHandler> logger)
    {
        _context = context;
        _channels = channels;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Sends the test message.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What became of it; <c>NOTIFICATION_CHANNEL_NOT_FOUND</c> when no installed channel has that id.</returns>
    public async Task<Result<NotificationTestResultDto>> HandleAsync(TestNotificationChannelCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        if (!_channels.ListInstalled().Any(c => string.Equals(c.PluginId, cmd.PluginId, StringComparison.Ordinal)))
        {
            return Result<NotificationTestResultDto>.FailureCode(HostpanelErrorCodes.NOTIFICATION_CHANNEL_NOT_FOUND);
        }

        if (await _channels.ActivateAsync(cmd.PluginId, ct) is not { } plugin)
        {
            return Result.Success(new NotificationTestResultDto("Unavailable", "not_configured"));
        }

        var locale = await _context.NotificationChannelSubscriptions.AsNoTracking()
            .Where(s => s.PluginId == cmd.PluginId)
            .Select(s => s.Locale)
            .FirstOrDefaultAsync(ct) ?? NotificationChannelCatalogue.DefaultLocale;

        var now = _clock.UtcNow;
        var message = NotificationMessage.Create(
            NotificationOutbox.EventIdFor(NotificationEventKinds.ChannelTest, now.UtcTicks.ToString(CultureInfo.InvariantCulture)),
            NotificationEventKinds.ChannelTest,
            NotificationAudience.Staff,
            locale,
            NotificationTextRenderer.Render(NotificationEventKinds.ChannelTest, locale),
            null,
            null,
            null,
            null,
            now);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(CallTimeout);
        try
        {
            var result = await plugin.DeliverAsync(message, limit.Token);
            return result is not null && result.IsWellFormed()
                ? Result.Success(new NotificationTestResultDto(result.Outcome.ToString(), result.Reason))
                : Result.Success(new NotificationTestResultDto("Unavailable", "malformed_answer"));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result.Success(new NotificationTestResultDto("Unavailable", "channel_timeout"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                "Notification channel '{PluginId}' failed the test message with {ExceptionType}.", cmd.PluginId, ex.GetType().Name);
            return Result.Success(new NotificationTestResultDto("Unavailable", "channel_error"));
        }
    }
}
