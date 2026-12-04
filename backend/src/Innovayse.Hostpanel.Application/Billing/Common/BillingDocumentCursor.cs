using System.Buffers.Text;
using System.Globalization;
using System.Text;
using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// The opaque cursor of the paged billing document read (<see cref="IPluginHostBillingDocumentsApi"/>): the last document
/// id of a page, bound to the query that read it. It is base64url text of
/// <c>v1:{kind}:{changedSince ticks or -}:{client id or -}:{last id}</c>.
/// </summary>
/// <remarks>
/// The cursor is not signed, on purpose: it only says where a keyset page starts, and a plugin allowed to page may read
/// every document of the kind anyway, so a forged position reaches nothing it could not reach by paging. What it must not
/// do is carry one query's position into another (a cursor of invoices applied to credit notes, or to another
/// <c>ChangedSince</c> or <c>ClientId</c>, would silently skip documents), so the query it came from is in the cursor and
/// <see cref="Parse"/> refuses it under any other query.
/// </remarks>
public static class BillingDocumentCursor
{
    /// <summary>The format version, so a later format can tell its own cursors from these.</summary>
    private const string Version = "v1";

    /// <summary>What stands for an absent <c>ChangedSince</c> or <c>ClientId</c>.</summary>
    private const string NoFilter = "-";

    /// <summary>Builds the cursor of the page that follows the document <paramref name="lastId"/>.</summary>
    /// <param name="query">The query the page was read for.</param>
    /// <param name="lastId">The id of the last document of the page.</param>
    /// <returns>The opaque cursor.</returns>
    public static string Create(BillingDocumentQuery query, int lastId)
    {
        ArgumentNullException.ThrowIfNull(query);

        var text = string.Join(
            ':',
            Version,
            ((int)query.Kind).ToString(CultureInfo.InvariantCulture),
            FilterOf(query),
            ClientOf(query),
            lastId.ToString(CultureInfo.InvariantCulture));
        return Base64Url.EncodeToString(Encoding.ASCII.GetBytes(text));
    }

    /// <summary>Reads the position a cursor holds, refusing a cursor that is malformed or was issued for another query.</summary>
    /// <param name="query">The query the cursor is presented with; its <see cref="BillingDocumentQuery.Cursor"/> is read.</param>
    /// <returns>The id after which the page starts; <c>0</c> when the query has no cursor.</returns>
    /// <exception cref="ArgumentException">The cursor is malformed or bound to another query.</exception>
    public static int Parse(BillingDocumentQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Cursor is null)
        {
            return 0;
        }

        string text;
        try
        {
            text = Encoding.ASCII.GetString(Base64Url.DecodeFromChars(query.Cursor));
        }
        catch (FormatException)
        {
            throw Foreign();
        }

        var parts = text.Split(':');
        if (parts.Length != 5
            || parts[0] != Version
            || parts[1] != ((int)query.Kind).ToString(CultureInfo.InvariantCulture)
            || parts[2] != FilterOf(query)
            || parts[3] != ClientOf(query)
            || !int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var lastId)
            || lastId <= 0)
        {
            throw Foreign();
        }

        return lastId;
    }

    /// <summary>The <c>ChangedSince</c> part of a cursor: its UTC ticks, or <see cref="NoFilter"/>.</summary>
    /// <param name="query">The query.</param>
    /// <returns>The text.</returns>
    private static string FilterOf(BillingDocumentQuery query) =>
        query.ChangedSince is { } since ? since.UtcTicks.ToString(CultureInfo.InvariantCulture) : NoFilter;

    /// <summary>The <c>ClientId</c> part of a cursor: the client id, or <see cref="NoFilter"/>.</summary>
    /// <param name="query">The query.</param>
    /// <returns>The text.</returns>
    private static string ClientOf(BillingDocumentQuery query) =>
        query.ClientId is { } clientId ? clientId.ToString(CultureInfo.InvariantCulture) : NoFilter;

    /// <summary>The refusal of a cursor this query did not issue; it never echoes the cursor.</summary>
    /// <returns>The exception to throw.</returns>
    private static ArgumentException Foreign() =>
        new("The cursor is not one this query issued.", nameof(BillingDocumentQuery.Cursor));
}
