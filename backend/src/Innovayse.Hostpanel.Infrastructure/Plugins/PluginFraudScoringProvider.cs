using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fraud;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Fraud.Common;
using Innovayse.Hostpanel.Domain.Fraud.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// The external scoring service of the fraud check: every loaded plugin that declares the
/// <see cref="PluginCapabilities.FraudScoring"/> capability, activated through <see cref="PluginActivator"/>, asked in plugin
/// id order until one answers. It fails open: a plugin that is off, misconfigured, throws, runs past
/// <see cref="DefaultTimeout"/> or answers something malformed is skipped, and with no answer the local score decides alone.
/// </summary>
public sealed class PluginFraudScoringProvider : IFraudScoringProvider
{
    /// <summary>
    /// How long one plugin may take. The check runs on the request path of a sign-up or a checkout, so a slow service is
    /// given up on rather than waited for.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Turns each scoring plugin into an instance once its settings allow it.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Registry of plugins loaded at startup, read for the scoring ones.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Where a skipped plugin is logged, by id and cause only: never the request or the plugin's own text.</summary>
    private readonly ILogger<PluginFraudScoringProvider> _logger;

    /// <summary>How long one plugin may take.</summary>
    private readonly TimeSpan _timeout;

    /// <summary>Initializes a new instance of the <see cref="PluginFraudScoringProvider"/> class.</summary>
    /// <param name="activator">Turns each scoring plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of plugins loaded at startup, read for the scoring ones.</param>
    /// <param name="logger">Where a skipped plugin is logged.</param>
    public PluginFraudScoringProvider(
        PluginActivator activator, PluginRegistry registry, ILogger<PluginFraudScoringProvider> logger)
        : this(activator, registry, logger, DefaultTimeout)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PluginFraudScoringProvider"/> class with its time limit given.</summary>
    /// <param name="activator">Turns each scoring plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of plugins loaded at startup, read for the scoring ones.</param>
    /// <param name="logger">Where a skipped plugin is logged.</param>
    /// <param name="timeout">How long one plugin may take; positive.</param>
    internal PluginFraudScoringProvider(
        PluginActivator activator, PluginRegistry registry, ILogger<PluginFraudScoringProvider> logger, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(activator);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        _activator = activator;
        _registry = registry;
        _logger = logger;
        _timeout = timeout;
    }

    /// <inheritdoc/>
    public async Task<FraudProviderAssessmentDto?> ScoreAsync(FraudProviderContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var scoringPlugins = _registry.LoadedPlugins
            .Where(plugin => plugin.Manifest.Capabilities.Contains(PluginCapabilities.FraudScoring, StringComparer.Ordinal))
            .OrderBy(plugin => plugin.Manifest.Id, StringComparer.Ordinal)
            .ToList();
        if (scoringPlugins.Count == 0)
        {
            return null;
        }

        var request = ToPluginContext(context);
        foreach (var plugin in scoringPlugins)
        {
            ct.ThrowIfCancellationRequested();
            if (await AskAsync(plugin, request, ct) is { } assessment)
            {
                return assessment;
            }
        }

        return null;
    }

    /// <summary>Builds what a plugin is told: the host knows no address, order reference or amount before the order exists.</summary>
    /// <param name="context">What the fraud check asks.</param>
    /// <returns>The SDK context.</returns>
    internal static FraudScoringContext ToPluginContext(FraudProviderContext context)
    {
        var email = string.IsNullOrWhiteSpace(context.Email) ? null : context.Email.Trim().ToLowerInvariant();
        var at = email?.LastIndexOf('@') ?? -1;
        var domain = email is not null && at > 0 && at < email.Length - 1 ? email[(at + 1)..] : null;
        var country = string.IsNullOrWhiteSpace(context.BillingCountry) ? null : context.BillingCountry.Trim().ToUpperInvariant();
        var kind = context.Kind == FraudCheckKind.Registration ? FraudScoringEvent.Registration : FraudScoringEvent.Order;

        return new FraudScoringContext(kind, context.IpAddress, email, domain, country, null, null, null, null);
    }

    /// <summary>Checks a plugin's answer and puts it in the host's terms.</summary>
    /// <param name="score">The answer.</param>
    /// <returns>The assessment, or <see langword="null"/> when the score is out of range or the reasons are missing.</returns>
    internal static FraudProviderAssessmentDto? ToAssessment(FraudScore score)
    {
        if (score.Score is < FraudScore.MinScore or > FraudScore.MaxScore || score.Reasons is null)
        {
            return null;
        }

        // A reason this host does not know (a newer SDK's) is dropped, not guessed; a malformed country is no country.
        var reasons = score.Reasons
            .Select(reason => reason switch
            {
                FraudScoreReason.HighRisk => FraudReasonCode.ProviderHighRisk,
                FraudScoreReason.AnonymousIp => FraudReasonCode.AnonymousIp,
                _ => (FraudReasonCode?)null,
            })
            .OfType<FraudReasonCode>()
            .Distinct()
            .ToList();
        var country = score.IpCountry is { } ipCountry && FraudScore.IsCountry(ipCountry) ? ipCountry.ToUpperInvariant() : null;

        return new FraudProviderAssessmentDto(score.Score, reasons, country);
    }

    /// <summary>Asks one plugin, within the time limit, and swallows every failure of the plugin.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="request">What it is asked.</param>
    /// <param name="ct">The caller's cancellation token; its cancellation is not swallowed.</param>
    /// <returns>The checked assessment, or <see langword="null"/>.</returns>
    private async Task<FraudProviderAssessmentDto?> AskAsync(LoadedPlugin plugin, FraudScoringContext request, CancellationToken ct)
    {
        var id = plugin.Manifest.Id;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_timeout);
        try
        {
            // The activator logs a misconfigured plugin; one the admin left off is a normal state and is skipped quietly.
            var activation = await _activator.ActivateAsync<IFraudScoringPlugin>(plugin, limit.Token);
            if (activation.Instance is not { } instance)
            {
                return null;
            }

            if (await instance.ScoreAsync(request, limit.Token) is not { } score)
            {
                return null;
            }

            var assessment = ToAssessment(score);
            if (assessment is null)
            {
                _logger.LogWarning("Fraud scoring plugin '{Module}' gave a malformed answer; it is ignored.", id);
            }

            return assessment;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Fraud scoring plugin '{Module}' did not answer within {Timeout}; it is skipped.", id, _timeout);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A plugin is third-party code, so any fault leaves the local score to decide. Only the exception type is logged:
            // the message is the plugin's own text and may carry what it was asked about.
            _logger.LogWarning("Fraud scoring plugin '{Module}' failed with {ExceptionType}; it is skipped.", id, ex.GetType().Name);
            return null;
        }
    }
}
