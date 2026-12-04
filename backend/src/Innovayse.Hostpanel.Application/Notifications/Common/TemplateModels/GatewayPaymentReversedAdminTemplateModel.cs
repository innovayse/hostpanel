namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the staff alert about a gateway payment reported as no longer paid after the invoice was settled through it.</summary>
/// <param name="Invoice">The invoice, read as <c>{{ invoice.id }}</c>.</param>
/// <param name="Client">The owning client, read as <c>{{ client.id }}</c>.</param>
/// <param name="Module">The payment plugin id, read as <c>{{ module }}</c>.</param>
/// <param name="InvoiceReopened">
/// Whether the host recorded the reversal and reopened the invoice, read as <c>{{ invoice_reopened }}</c>; <see langword="false"/>
/// when the invoice and the ledger were left as they were.
/// </param>
public sealed record GatewayPaymentReversedAdminTemplateModel(
    InvoiceRefTemplateData Invoice,
    ClientRefTemplateData Client,
    string Module,
    bool InvoiceReopened) : EmailTemplateModel;
