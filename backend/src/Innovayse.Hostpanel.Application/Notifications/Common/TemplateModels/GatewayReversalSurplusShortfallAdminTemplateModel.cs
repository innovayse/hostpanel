namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>
/// Data for the staff alert about a reversed gateway payment whose part beyond the invoice could not all be taken back off
/// the client's credit balance.
/// </summary>
/// <param name="Invoice">The invoice, read as <c>{{ invoice.id }}</c>.</param>
/// <param name="Client">The owning client, read as <c>{{ client.id }}</c>.</param>
/// <param name="Module">The payment plugin id, read as <c>{{ module }}</c>.</param>
/// <param name="Currency">ISO 4217 code of the amounts, read as <c>{{ currency }}</c>.</param>
/// <param name="TakenFromCredit">The part taken back off the balance, read as <c>{{ taken_from_credit }}</c>.</param>
/// <param name="Shortfall">The part the balance could not cover, read as <c>{{ shortfall }}</c>.</param>
public sealed record GatewayReversalSurplusShortfallAdminTemplateModel(
    InvoiceRefTemplateData Invoice,
    ClientRefTemplateData Client,
    string Module,
    string Currency,
    decimal TakenFromCredit,
    decimal Shortfall) : EmailTemplateModel;
