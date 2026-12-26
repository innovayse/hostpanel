namespace Innovayse.Hostpanel.Application.Billing.Commands.LinkOrderServiceToInvoice;

/// <summary>
/// Links the product line of an order's invoice to the service the order created, so the invoice shows on that
/// service. The invoice is raised before the service exists, so fulfilment sends this once the service is created.
/// </summary>
/// <param name="InvoiceId">The order's invoice.</param>
/// <param name="ProductId">The product the service was ordered for.</param>
/// <param name="ServiceId">The service created for the order line.</param>
public sealed record LinkOrderServiceToInvoiceCommand(int InvoiceId, int ProductId, int ServiceId);
