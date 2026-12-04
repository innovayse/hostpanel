using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Plugins.Common;
using Innovayse.Hostpanel.Application.Services.Common;

/*
 * The billing documents half of the plugin host API (IPluginHostBillingDocumentsApi), an Application service for the same
 * reason PluginOrderReadService is: the host API is an Infrastructure adapter that holds no data context, so it hands this
 * service the call's binding.
 *
 * Visibility before capability (security.md): the read spans every client, so who may read is decided before anything is
 * read. The area comes from the binding, never from the plugin, and the plugin must be an enabled accounting sync plugin
 * at the moment of the call; anything else is NotAllowed and no query runs. Only then are the page size and the cursor
 * checked, so a plugin that may not read learns nothing about the shape of a valid cursor either.
 */

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Serves <see cref="IPluginHostBillingDocumentsApi.GetBillingDocumentsAsync"/>: one page of issued invoices or credit
/// notes, for an admin-area call of an enabled plugin that declares the <c>accountingSync</c> capability.
/// </summary>
public sealed class PluginBillingDocumentsService
{
    /// <summary>Tells whether the calling plugin is an enabled accounting sync plugin.</summary>
    private readonly IAccountingSyncPluginResolver _plugins;

    /// <summary>Reads the documents as the plugin receives them.</summary>
    private readonly BillingDocumentReader _reader;

    /// <summary>Initializes a new instance of the <see cref="PluginBillingDocumentsService"/> class.</summary>
    /// <param name="plugins">Tells whether the calling plugin is an enabled accounting sync plugin.</param>
    /// <param name="reader">Reads the documents as the plugin receives them.</param>
    public PluginBillingDocumentsService(IAccountingSyncPluginResolver plugins, BillingDocumentReader reader)
    {
        _plugins = plugins;
        _reader = reader;
    }

    /// <summary>Reads one page of billing documents for the calling plugin, or refuses.</summary>
    /// <param name="binding">The call; its area and plugin decide whether it may read.</param>
    /// <param name="query">Which documents and which page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or <see cref="PluginHostAccessFailure.NotAllowed"/> when the call may not read billing documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="binding"/> or <paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The page size is out of range, the client id is not positive, or the cursor is not one this query issued.
    /// </exception>
    public async Task<PluginHostOutcome<BillingDocumentPage>> ReadPageAsync(
        PluginCallBinding binding, BillingDocumentQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(query);

        if (binding.Area != PluginArea.Admin || !await _plugins.IsActiveAsync(binding.PluginId, ct))
        {
            return PluginHostOutcome<BillingDocumentPage>.Refused(PluginHostAccessFailure.NotAllowed);
        }

        if (query.PageSize is < 1 or > IPluginHostBillingDocumentsApi.MaxPageSize)
        {
            throw new ArgumentException(
                $"The page size must be from 1 to {IPluginHostBillingDocumentsApi.MaxPageSize}.", nameof(query));
        }

        if (query.ClientId is < 1)
        {
            throw new ArgumentException("The client id must be positive.", nameof(query));
        }

        if (!Enum.IsDefined(query.Kind))
        {
            throw new ArgumentException("The document kind is not one the host knows.", nameof(query));
        }

        return PluginHostOutcome<BillingDocumentPage>.Granted(await _reader.ReadPageAsync(binding.PluginId, query, ct));
    }
}
