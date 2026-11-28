using Innovayse.Hostpanel.Application.Billing.Common;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>Words a document prints that are not fixed text: the name of the payment method an invoice stores.</summary>
public static class DocumentPdfLabelsExtensions
{
    /// <summary>
    /// Names a stored payment method in the language of the labels. A built-in method is translated; a gateway plugin
    /// records a payment under its plugin id, so that id is printed with the name <see cref="PaymentGatewayNames"/> gave it;
    /// a method with neither is printed as stored.
    /// </summary>
    /// <param name="labels">The words of the document.</param>
    /// <param name="method">The payment method the invoice stores.</param>
    /// <param name="gatewayNames">The gateway names <see cref="PaymentGatewayNames.NameAsync"/> answered for the method.</param>
    /// <returns>The name to print.</returns>
    public static string PaymentMethodName(this DocumentPdfLabels labels, string method, IReadOnlyDictionary<string, string> gatewayNames) =>
        labels.BuiltInPaymentMethodText(method)
        ?? gatewayNames.GetValueOrDefault(method)
        ?? method;
}
