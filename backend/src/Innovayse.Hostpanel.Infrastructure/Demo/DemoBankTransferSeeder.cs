using Innovayse.Hostpanel.Application.Billing.Constants;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Demo;

/// <summary>
/// Switches the built-in bank transfer on in the demo, with fictional bank details. A payment method is offered only when a
/// payment plugin is loaded or bank transfer is on; the demo loads no plugin and refuses to save an integration, so without
/// this no visitor could place an order. Like the portal settings, the values are written again on every seed.
/// </summary>
internal sealed class DemoBankTransferSeeder
{
    /// <summary>The account holder shown to the payer.</summary>
    internal const string AccountName = "Hostpanel Demo LLC";

    /// <summary>The IBAN shown to the payer; its check digits are zero, so no bank accepts it.</summary>
    internal const string Iban = "XX00 DEMO 0000 0000 0000";

    /// <summary>The bank shown to the payer.</summary>
    internal const string BankName = "Demo Bank";

    /// <summary>The note that tells the payer not to send money.</summary>
    internal const string Instructions = "This is a demo. The account does not exist: do not send any money.";

    /// <summary>The values the demo sets, by setting key.</summary>
    private static readonly DemoSettingValue[] Values =
    [
        new(IntegrationSettingKeys.EnabledKey(BuiltInPaymentModules.BankTransferIntegrationSlug), IntegrationSettingKeys.EnabledValue),
        new(FieldKey(BankTransferFields.AccountName), AccountName),
        new(FieldKey(BankTransferFields.Iban), Iban),
        new(FieldKey(BankTransferFields.BankName), BankName),
        new(FieldKey(BankTransferFields.Instructions), Instructions),
    ];

    /// <summary>The data context the settings are read and saved through.</summary>
    private readonly AppDbContext _db;

    /// <summary>Creates the seeder.</summary>
    /// <param name="db">The data context the settings are read and saved through.</param>
    public DemoBankTransferSeeder(AppDbContext db) => _db = db;

    /// <summary>Creates the bank transfer settings that are missing and restores the ones that differ.</summary>
    /// <param name="ct">Cancels the save.</param>
    /// <returns>A task that completes once the settings are saved.</returns>
    public async Task SeedAsync(CancellationToken ct)
    {
        var keys = Values.Select(v => v.Key).ToList();
        var rows = await _db.Settings.Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, ct);

        foreach (var (key, value) in Values)
        {
            if (!rows.TryGetValue(key, out var row))
            {
                _db.Settings.Add(Setting.Create(key, value, description: null));
            }
            else if (row.Value != value)
            {
                row.UpdateValue(value);
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    /// <summary>The setting key of one bank transfer field.</summary>
    /// <param name="field">The field, one of <see cref="BankTransferFields"/>.</param>
    /// <returns>The setting key.</returns>
    private static string FieldKey(string field) =>
        IntegrationSettingKeys.FieldKey(BuiltInPaymentModules.BankTransferIntegrationSlug, field);
}
