namespace Innovayse.Hostpanel.Application.Billing.Currencies.Commands.ReleaseManualRate;

/// <summary>Lets the scheduled rate refresh overwrite a rate that was set by hand again.</summary>
/// <remarks>The stored rate is not changed here; the next refresh replaces it with the source's quote.</remarks>
/// <param name="Code">
/// ISO 4217 alpha code of the currency to release, any case. Nullable for the same reason as
/// <c>UpsertCurrencyCommand.Code</c>: it comes from the route.
/// </param>
public sealed record ReleaseManualRateCommand(string? Code);
