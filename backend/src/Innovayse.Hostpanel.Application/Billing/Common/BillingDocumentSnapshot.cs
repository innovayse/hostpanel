using System.Text.Json;
using Hostpanel.Sdk.Plugins.Accounting;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// The stored form of a <see cref="BillingDocument"/> kept on an accounting event record whose document was deleted
/// (<see cref="Domain.Billing.AccountingEventRecord.DocumentSnapshot"/>): plain JSON of the SDK record, so the event built
/// from it is the one the plugin would have received before the delete.
/// </summary>
public static class BillingDocumentSnapshot
{
    /// <summary>The one set of options a snapshot is written and read with, so both sides always agree.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Writes a document to its stored form.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The JSON text.</returns>
    public static string Serialize(BillingDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return JsonSerializer.Serialize(document, Options);
    }

    /// <summary>Reads a document back from its stored form.</summary>
    /// <param name="snapshot">The JSON text written by <see cref="Serialize"/>.</param>
    /// <returns>The document, or <see langword="null"/> when the text holds none.</returns>
    /// <exception cref="JsonException">The text is not a stored document.</exception>
    public static BillingDocument? Deserialize(string snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot);
        return JsonSerializer.Deserialize<BillingDocument>(snapshot, Options);
    }
}
