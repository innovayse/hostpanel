using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>Words a document prints that are not fixed text: the name of the payment method an invoice stores.</summary>
public static class DocumentPdfLabelsExtensions
{
    /// <summary>
    /// Names a stored payment method in the language of the labels. A built-in method is translated; a gateway plugin
    /// records a payment under its plugin id, so that id is named with the loaded payment plugin's display name; any other
    /// method is printed as stored.
    /// </summary>
    /// <param name="labels">The words of the document.</param>
    /// <param name="method">The payment method the invoice stores.</param>
    /// <param name="plugins">The loaded plugins, whose payment manifests name the gateways.</param>
    /// <returns>The name to print.</returns>
    public static string PaymentMethodName(this DocumentPdfLabels labels, string method, IPluginRegistry plugins) =>
        labels.BuiltInPaymentMethodText(method)
        ?? plugins.GetLoadedManifests()
            .FirstOrDefault(m => m.Type == PluginType.Payment && string.Equals(m.Id, method, StringComparison.OrdinalIgnoreCase))?.Name
        ?? method;
}
