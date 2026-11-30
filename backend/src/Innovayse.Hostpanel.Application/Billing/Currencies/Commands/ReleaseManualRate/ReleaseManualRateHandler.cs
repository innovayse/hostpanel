using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Currencies.Commands.ReleaseManualRate;

/// <summary>Clears the manual pin on a currency's rate so the next scheduled refresh may overwrite it.</summary>
public sealed class ReleaseManualRateHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>
    ///     Initializes the handler.
    /// </summary>
    /// <param name="context">The module's data context.</param>
    public ReleaseManualRateHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>
    ///     Handles the command.
    /// </summary>
    /// <param name="cmd">The currency to release.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>CURRENCY_NOT_FOUND</c> when the code names no configured currency.</returns>
    public async Task<Result> HandleAsync(ReleaseManualRateCommand cmd, CancellationToken ct)
    {
        var code = cmd.Code!.ToUpperInvariant();
        var currency = await _context.Currencies.FirstOrDefaultAsync(c => c.Code == code, ct);
        if (currency is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CURRENCY_NOT_FOUND);
        }

        currency.ReleaseManualRate();
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
