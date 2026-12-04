using Innovayse.Hostpanel.Application.Clients.Commands.RecordClientEmailChanged;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// Notices, at sign-in through an external sign-on provider, that the person's e-mail address changed at the provider.
/// Where the provider owns the address it changes there, outside this product, so the sign-in is the first moment the
/// change can be seen. When the person's client agreed to notification channel e-mail for another address than the one
/// the provider now asserts, the change is recorded (<c>ClientEmailChangedEvent</c>), so the stored consent is withdrawn
/// and the portal says why. Sending never depends on this: the dispatcher already refuses an address the consent was not
/// given for. Nothing is written when the address is the consented one, so an ordinary sign-in costs one read.
/// </summary>
/// <remarks>
/// Called from the sign-in callback with the subject and address of the token just validated, before any session
/// exists, so it is a service rather than a message: there is no caller to resolve yet.
/// </remarks>
public sealed class SignOnEmailChangeDetector
{
    /// <summary>The data context the consents are read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the Clients module is asked through, for the person's client and to record the change.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Fingerprints the asserted address.</summary>
    private readonly INotificationAddressFingerprints _fingerprints;

    /// <summary>The logger.</summary>
    private readonly ILogger<SignOnEmailChangeDetector> _logger;

    /// <summary>Initializes a new instance of the <see cref="SignOnEmailChangeDetector"/> class.</summary>
    /// <param name="context">The data context the consents are read from.</param>
    /// <param name="bus">The bus the Clients module is asked through.</param>
    /// <param name="fingerprints">Fingerprints the asserted address.</param>
    /// <param name="logger">The logger.</param>
    public SignOnEmailChangeDetector(
        IHostpanelDbContext context,
        IMessageBus bus,
        INotificationAddressFingerprints fingerprints,
        ILogger<SignOnEmailChangeDetector> logger)
    {
        _context = context;
        _bus = bus;
        _fingerprints = fingerprints;
        _logger = logger;
    }

    /// <summary>
    /// Runs <see cref="DetectAsync"/> without letting a failure end the sign-in: sending never depends on the detection
    /// (the dispatcher compares address fingerprints itself), so a failure is logged and the sign-in goes on. Only the
    /// failure's type is logged, never its message, the subject or the address, so no personal data reaches the log.
    /// Cancellation of <paramref name="ct"/> still propagates.
    /// </summary>
    /// <param name="subject">The person's subject id, from the validated token.</param>
    /// <param name="email">The address the provider asserted in the validated token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a change was recorded; <see langword="false"/> otherwise or on failure.</returns>
    public async Task<bool> DetectBestEffortAsync(string? subject, string? email, CancellationToken ct)
    {
        try
        {
            return await DetectAsync(subject, email, ct);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            _logger.LogWarning(
                "Sign-on e-mail change detection failed ({ExceptionType}); the sign-in continues.", ex.GetType().Name);
            return false;
        }
    }

    /// <summary>
    /// Records an e-mail change of the person's client when the asserted address is not the consented one. A granted
    /// consent without a fingerprint covers no address, so no asserted address can be a change of it: it is ignored.
    /// </summary>
    /// <param name="subject">The person's subject id, from the validated token.</param>
    /// <param name="email">The address the provider asserted in the validated token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a change was recorded.</returns>
    public async Task<bool> DetectAsync(string? subject, string? email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var client = await _bus.FindClientBriefBySubjectAsync(subject, ct);
        if (client is null)
        {
            return false;
        }

        var consent = await _context.ClientNotificationConsents.AsNoTracking()
            .Where(n => n.ClientId == client.Id
                && n.AddressKind == NotificationAddressKind.Email
                && n.IsGranted
                && n.AddressFingerprint != null)
            .FirstOrDefaultAsync(ct);
        if (consent is null || consent.Covers(_fingerprints.Compute(NotificationAddressKind.Email, email)))
        {
            return false;
        }

        var recorded = await _bus.InvokeAsync<Result>(new RecordClientEmailChangedCommand(client.Id), ct);
        return recorded.IsSuccess;
    }
}
