using Innovayse.Hostpanel.Application.Billing.Currencies.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Currencies.Commands.UpdateExchangeRates;

/// <summary>
/// Refreshes every non-base currency's rate from the upstream rate source, except a rate set by hand
/// (reported back as manual). A currency the source does not quote keeps the rate it had and is
/// reported back as missing rather than zeroed.
/// </summary>
public sealed class UpdateExchangeRatesHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Where today's rates are read from.</summary>
    private readonly IExchangeRateSource _source;

    /// <summary>Reads which bank the operator chose to take the rates from.</summary>
    private readonly ExchangeRateSettingsReader _settings;

    /// <summary>The clock the rate change moment is read from.</summary>
    private readonly IClock _clock;

    /// <summary>
    ///     Initializes the handler.
    /// </summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="source">Where today's rates are read from.</param>
    /// <param name="settings">Reads which bank the operator chose to take the rates from.</param>
    /// <param name="clock">The clock the rate change moment is read from.</param>
    public UpdateExchangeRatesHandler(
        IHostpanelDbContext context, IExchangeRateSource source, ExchangeRateSettingsReader settings, IClock clock)
    {
        _context = context;
        _source = source;
        _settings = settings;
        _clock = clock;
    }

    /// <summary>
    ///     Handles the command.
    /// </summary>
    /// <param name="cmd">The command; it carries no input.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Which currencies were updated, which the source did not quote and which were left alone as manual, or
    /// <c>BASE_CURRENCY_NOT_CONFIGURED</c> when no currency is marked as the base, or the source's
    /// own refusal: <c>EXCHANGE_RATE_SOURCE_UNAVAILABLE</c> (nothing is changed) or
    /// <c>EXCHANGE_RATE_BASE_NOT_QUOTED</c>.
    /// </returns>
    public async Task<Result<UpdateExchangeRatesResultDto>> HandleAsync(
        UpdateExchangeRatesCommand cmd, CancellationToken ct)
    {
        var all = await _context.Currencies.ToListAsync(ct);

        var baseCurrency = all.Find(c => c.IsBase);
        if (baseCurrency is null)
        {
            return Result<UpdateExchangeRatesResultDto>.FailureCode(
                HostpanelErrorCodes.BASE_CURRENCY_NOT_CONFIGURED);
        }

        // A rate set by hand is the operator's decision: it is not even asked of the source.
        var others = all.Where(c => !c.IsBase && !c.IsRateManual).ToList();
        var manual = all.Where(c => c.IsRateManual).Select(c => c.Code).ToList();
        var provider = await _settings.ProviderAsync(ct);
        var quoted = await _source.QuoteAsync(
            new ExchangeRateLookup(provider, baseCurrency.Code, others.Select(c => c.Code).ToList()), ct);
        if (quoted.IsFailure)
        {
            return Result<UpdateExchangeRatesResultDto>.FailureCode(quoted.ErrorCode!);
        }

        var rates = quoted.Value!.RatesToBase;

        var now = _clock.UtcNow;
        List<string> updated = [];
        List<string> missing = [];

        foreach (var currency in others)
        {
            if (rates.TryGetValue(currency.Code, out var rate))
            {
                currency.UpdateRate(rate, now);
                updated.Add(currency.Code);
            }
            else
            {
                missing.Add(currency.Code);
            }
        }

        await _context.SaveChangesAsync(ct);
        return Result<UpdateExchangeRatesResultDto>.Success(new UpdateExchangeRatesResultDto(updated, missing, manual));
    }
}
