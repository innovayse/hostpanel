using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Seeding;

/// <summary>
/// Seeds the client email about an invoice reopened because the gateway took its payment back, in every supported
/// language, the first time it is needed (the pattern of <see cref="RenewalTemplatesSeeder"/>): a runtime seed lets an
/// operator edit the copy and never overwrites the edit.
/// </summary>
public static class InvoicePaymentReversedTemplatesSeeder
{
    /// <summary>Slug of the client email about an invoice reopened after its payment was reversed.</summary>
    public const string Slug = "invoice-payment-reversed";

    /// <summary>Adds whichever language version of the template is missing.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once every version exists.</returns>
    public static Task EnsureSeededAsync(IHostpanelDbContext context, CancellationToken ct)
    {
        return EmailTemplateSeeding.AddMissingAsync(context, Versions(), ct);
    }

    /// <summary>The "payment reversed, invoice reopened" email, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Versions() => EmailTemplateSeeding.Branded(
        Slug,
        "Sent to the client when the payment gateway took back a payment already recorded on an invoice (it failed after confirmation or was charged back) and the invoice was reopened.",
        [
            new SeededEmailVersion("Payment reversed: invoice #{{ invoice.id }} is unpaid again | {{ site.name }}", new SeededEmailCopy(
                "en",
                "Your payment was reversed",
                ["The payment for invoice #{{ invoice.id }} was reversed by the payment provider, so the invoice is unpaid again. {{ invoice.amount_due }} {{ invoice.currency }} is due. Please open the invoice to pay it."],
                "{{ invoice.url }}",
                "Pay invoice",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Платёж отменён: счёт №{{ invoice.id }} снова не оплачен | {{ site.name }}", new SeededEmailCopy(
                "ru",
                "Ваш платёж отменён",
                ["Платёжный провайдер отменил платёж по счёту №{{ invoice.id }}, поэтому счёт снова не оплачен. К оплате: {{ invoice.amount_due }} {{ invoice.currency }}. Откройте счёт, чтобы оплатить его."],
                "{{ invoice.url }}",
                "Оплатить счёт",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Վճարումը չեղարկվել է՝ №{{ invoice.id }} հաշիվը կրկին չվճարված է | {{ site.name }}", new SeededEmailCopy(
                "hy",
                "Ձեր վճարումը չեղարկվել է",
                ["Վճարային մատակարարը չեղարկել է №{{ invoice.id }} հաշվի վճարումը, ուստի հաշիվը կրկին չվճարված է։ Վճարման ենթակա է {{ invoice.amount_due }} {{ invoice.currency }}։ Բացեք հաշիվը՝ այն վճարելու համար։"],
                "{{ invoice.url }}",
                "Վճարել հաշիվը",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Zahlung rückgängig gemacht: Rechnung Nr. {{ invoice.id }} ist wieder offen | {{ site.name }}", new SeededEmailCopy(
                "de",
                "Ihre Zahlung wurde rückgängig gemacht",
                ["Der Zahlungsanbieter hat die Zahlung der Rechnung Nr. {{ invoice.id }} rückgängig gemacht, daher ist die Rechnung wieder offen. Fällig sind {{ invoice.amount_due }} {{ invoice.currency }}. Bitte öffnen Sie die Rechnung, um sie zu bezahlen."],
                "{{ invoice.url }}",
                "Rechnung bezahlen",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago revertido: la factura n.º {{ invoice.id }} vuelve a estar pendiente | {{ site.name }}", new SeededEmailCopy(
                "es",
                "Su pago se ha revertido",
                ["El proveedor de pagos revirtió el pago de la factura n.º {{ invoice.id }}, por lo que la factura vuelve a estar pendiente. Importe adeudado: {{ invoice.amount_due }} {{ invoice.currency }}. Abra la factura para pagarla."],
                "{{ invoice.url }}",
                "Pagar factura",
                Note: null,
                EchoButtonUrl: false)),
        ]);
}
