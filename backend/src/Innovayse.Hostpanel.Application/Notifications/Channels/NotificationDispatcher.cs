using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// One pass of the notification dispatch: claims the <see cref="NotificationDelivery"/> rows that are due, one at a
/// time, hands each to its channel plugin and records the answer. The scheduled chain and the pass started after a row
/// is written both run it.
/// </summary>
/// <remarks>
/// <para>
/// Delivery is at least once with the same event id, as the SDK contract says: a row is claimed and saved before the
/// channel is called, so of two dispatchers only one wins the save, and a dispatcher that dies leaves the row to the next
/// one once the lease has run out. A channel that throws, answers past <see cref="CallTimeout"/> or answers something
/// malformed is treated as a retry; only the exception type is logged, never the plugin's text or the message.
/// </para>
/// <para>
/// A row whose channel is switched off or misconfigured stays pending, with no attempt spent, until it is switched on;
/// rows that reached a final status are deleted after <see cref="Retention"/>, so the text of an enquiry is not kept.
/// </para>
/// </remarks>
public sealed class NotificationDispatcher
{
    /// <summary>How many rows one pass delivers at most.</summary>
    public const int BatchSize = 50;

    /// <summary>How long one channel call may take.</summary>
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long a claim holds; longer than the call, so a live call is never taken over.</summary>
    public static readonly TimeSpan Lease = TimeSpan.FromSeconds(60);

    /// <summary>How long a row with a final status is kept for staff.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    /// <summary>The data context the rows are read and saved through.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds and activates the channel plugins.</summary>
    private readonly INotificationChannelResolver _channels;

    /// <summary>Finds a client's consented address for a client message.</summary>
    private readonly ClientNotificationRecipients _recipients;

    /// <summary>The admin panel's address, for the links of staff messages.</summary>
    private readonly IOptions<AdminPanelOptions> _adminPanel;

    /// <summary>The clock.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<NotificationDispatcher> _logger;

    /// <summary>Initializes a new instance of the <see cref="NotificationDispatcher"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="channels">Finds and activates the channel plugins.</param>
    /// <param name="recipients">Finds a client's consented address for a client message.</param>
    /// <param name="adminPanel">The admin panel's address.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">Structured logger.</param>
    public NotificationDispatcher(
        IHostpanelDbContext context,
        INotificationChannelResolver channels,
        ClientNotificationRecipients recipients,
        IOptions<AdminPanelOptions> adminPanel,
        IClock clock,
        ILogger<NotificationDispatcher> logger)
    {
        _context = context;
        _channels = channels;
        _recipients = recipients;
        _adminPanel = adminPanel;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Runs one pass; a failing delivery belongs to its row and never stops the pass.</summary>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns>A task that completes when the pass ended.</returns>
    public async Task RunAsync(CancellationToken ct)
    {
        await PurgeAsync(ct);

        if (!await _context.NotificationDeliveries.AnyAsync(NotificationDelivery.DueFilter(_clock.UtcNow), ct))
        {
            return;
        }

        var active = new Dictionary<string, INotificationChannelPlugin>(StringComparer.Ordinal);
        foreach (var channel in _channels.ListInstalled())
        {
            if (await _channels.ActivateAsync(channel.PluginId, ct) is { } plugin)
            {
                active[channel.PluginId] = plugin;
            }
        }

        if (active.Count == 0)
        {
            _logger.LogInformation("Notification deliveries are due but no notification channel is switched on.");
            return;
        }

        var pluginIds = active.Keys.ToList();
        for (var attempted = 0; attempted < BatchSize; attempted++)
        {
            var now = _clock.UtcNow;
            var row = await _context.NotificationDeliveries
                .Where(NotificationDelivery.DueFilter(now))
                .Where(d => pluginIds.Contains(d.PluginId))
                .OrderBy(d => d.NextAttemptAt)
                .ThenBy(d => d.Id)
                .FirstOrDefaultAsync(ct);
            if (row is null)
            {
                break;
            }

            await DeliverAsync(row, active[row.PluginId], now, ct);
        }
    }

    /// <summary>Builds the SDK message of a row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="adminBaseUrl">The admin panel's base address.</param>
    /// <returns>The message; the admin link is left out unless the base address is https.</returns>
    internal static NotificationMessage ToMessage(NotificationDelivery row, string adminBaseUrl) => ToMessage(row, adminBaseUrl, null);

    /// <summary>Builds the SDK message of a row, with the client's address on a client message.</summary>
    /// <param name="row">The row.</param>
    /// <param name="adminBaseUrl">The admin panel's base address.</param>
    /// <param name="recipient">The client's consented address on a client message; <see langword="null"/> on a staff one.</param>
    /// <returns>The message; a client message carries no admin link.</returns>
    internal static NotificationMessage ToMessage(NotificationDelivery row, string adminBaseUrl, NotificationRecipient? recipient)
    {
        if (row.Audience == NotificationDeliveryAudience.Client)
        {
            return NotificationMessage.Create(
                row.EventId,
                row.Kind,
                NotificationAudience.Client,
                row.Locale,
                row.Text,
                row.Reference,
                null,
                null,
                recipient,
                row.OccurredAt);
        }

        Uri? adminUrl = null;
        if (row.AdminPath is { } path
            && Uri.TryCreate(adminBaseUrl.TrimEnd('/') + path, UriKind.Absolute, out var link)
            && NotificationMessage.IsHttpsAddress(link))
        {
            adminUrl = link;
        }

        return NotificationMessage.Create(
            row.EventId,
            row.Kind,
            NotificationAudience.Staff,
            row.Locale,
            row.Text,
            row.Reference,
            adminUrl,
            null,
            null,
            row.OccurredAt);
    }

    /// <summary>Claims one row, calls its channel and saves the outcome.</summary>
    /// <param name="row">The due row, tracked.</param>
    /// <param name="plugin">Its channel.</param>
    /// <param name="now">The moment it was found due.</param>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns>A task that completes when the outcome is saved or given up on.</returns>
    private async Task DeliverAsync(NotificationDelivery row, INotificationChannelPlugin plugin, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            var claimed = row.Claim(now, Lease);
            await _context.SaveChangesAsync(ct);
            if (!claimed)
            {
                return;
            }
        }
        catch (ConcurrencyConflictException)
        {
            _context.DetachAll();
            return;
        }

        NotificationRecipient? recipient = null;
        if (row.Audience == NotificationDeliveryAudience.Client)
        {
            // Asked again before every attempt, so an opt-out (or a removed address) stops a message already queued.
            var reachable = await _recipients.FindAsync(row, ct);
            if (reachable.Recipient is null)
            {
                row.MarkSkipped(reachable.SkipReason, _clock.UtcNow);
                await SaveOutcomeAsync(row, ct);
                return;
            }

            recipient = reachable.Recipient;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(CallTimeout);
        try
        {
            var result = await plugin.DeliverAsync(ToMessage(row, _adminPanel.Value.BaseUrl, recipient), timeout.Token);
            Apply(row, result);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            row.MarkRetry("channel_timeout", null, _clock.UtcNow);
            _logger.LogWarning("Notification channel '{PluginId}' did not answer within {Timeout}.", row.PluginId, CallTimeout);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            row.MarkRetry("channel_error", null, _clock.UtcNow);
            _logger.LogWarning(
                "Notification channel '{PluginId}' failed with {ExceptionType} on delivery {DeliveryId}.",
                row.PluginId,
                ex.GetType().Name,
                row.Id);
        }

        await SaveOutcomeAsync(row, ct);
    }

    /// <summary>Saves the outcome recorded on a claimed row; a failed save leaves the claim to run out.</summary>
    /// <param name="row">The row.</param>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns>A task that completes when saved or given up on.</returns>
    private async Task SaveOutcomeAsync(NotificationDelivery row, CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            // The row stays claimed; its lease runs out and the attempt is counted as abandoned.
            _context.DetachAll();
            _logger.LogError(ex, "Notification delivery {DeliveryId} could not save the outcome of its attempt.", row.Id);
        }
    }

    /// <summary>Records a channel's answer on the claimed row.</summary>
    /// <param name="row">The claimed row.</param>
    /// <param name="result">The answer.</param>
    private void Apply(NotificationDelivery row, NotificationDeliveryResult? result)
    {
        var now = _clock.UtcNow;
        if (result is null || !result.IsWellFormed())
        {
            row.MarkRetry("malformed_answer", null, now);
            _logger.LogWarning("Notification channel '{PluginId}' gave a malformed answer.", row.PluginId);
            return;
        }

        switch (result.Outcome)
        {
            case NotificationDeliveryOutcome.Delivered:
                row.MarkDelivered(now);
                break;
            case NotificationDeliveryOutcome.Skipped:
                row.MarkSkipped(result.Reason, now);
                break;
            case NotificationDeliveryOutcome.Failed:
                row.MarkFailed(result.Reason ?? "failed", now);
                _logger.LogWarning(
                    "Notification channel '{PluginId}' refused delivery {DeliveryId}: {Reason}.", row.PluginId, row.Id, result.Reason);
                break;
            default:
                row.MarkRetry(result.Reason ?? "retry_later", result.RetryAfter, now);
                break;
        }
    }

    /// <summary>Deletes the rows that reached a final status longer than <see cref="Retention"/> ago.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when they are deleted.</returns>
    private Task PurgeAsync(CancellationToken ct)
    {
        var before = _clock.UtcNow - Retention;
        return _context.NotificationDeliveries
            .Where(d => d.CompletedAt != null && d.CompletedAt < before)
            .Where(d => d.Status == NotificationDeliveryStatus.Delivered
                || d.Status == NotificationDeliveryStatus.Skipped
                || d.Status == NotificationDeliveryStatus.Failed)
            .ExecuteDeleteAsync(ct);
    }
}
