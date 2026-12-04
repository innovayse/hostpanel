using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Seeding;

/// <summary>
/// Seeds the client emails about a gateway refund that is not paid out at once (created, completed, failed), in every
/// supported language, the first time they are needed (the pattern of <see cref="CreditBalanceTemplatesSeeder"/>): a runtime
/// seed lets an operator edit the copy and never overwrites the edit. The copy names no payment provider.
/// </summary>
public static class PendingGatewayRefundTemplatesSeeder
{
    /// <summary>Slug of the client email that a refund was started and is waiting to be paid out.</summary>
    public const string CreatedSlug = "pending-gateway-refund-created";

    /// <summary>Slug of the client email that a refund was paid out.</summary>
    public const string CompletedSlug = "pending-gateway-refund-completed";

    /// <summary>Slug of the client email that a refund ended without a payout.</summary>
    public const string FailedSlug = "pending-gateway-refund-failed";

    /// <summary>Adds whichever language version of each template is missing.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once every version exists.</returns>
    public static Task EnsureSeededAsync(IHostpanelDbContext context, CancellationToken ct)
    {
        return EmailTemplateSeeding.AddMissingAsync(context, [.. Created(), .. Completed(), .. Failed()], ct);
    }

    /// <summary>The email that a refund is on its way, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Created() => EmailTemplateSeeding.Branded(
        CreatedSlug,
        "Sent to the client when a refund of an invoice payment was accepted by the payment provider but is not paid out yet. Carries the amount and, when the provider gave one, the link to claim the refund.",
        [
            new SeededEmailVersion("Your refund for invoice #{{ refund.invoice_id }} is on its way | {{ site.name }}", new SeededEmailCopy(
                "en",
                "Your refund is on its way",
                [
                    "We started a refund of {{ refund.amount }} {{ refund.currency }} for invoice #{{ refund.invoice_id }}. The payment provider has not paid it out yet.",
                    "{% if refund.has_claim_url %}To receive it, open this link: <a href=\"{{ refund.claim_url }}\">{{ refund.claim_url }}</a>{% endif %}",
                    "We will email you again once the money has been sent.",
                ],
                "{{ refund.invoice_url }}",
                "View invoice",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Возврат по счёту №{{ refund.invoice_id }} оформляется | {{ site.name }}", new SeededEmailCopy(
                "ru",
                "Ваш возврат оформляется",
                [
                    "Мы начали возврат {{ refund.amount }} {{ refund.currency }} по счёту №{{ refund.invoice_id }}. Платёжный провайдер ещё не выплатил его.",
                    "{% if refund.has_claim_url %}Чтобы получить его, откройте ссылку: <a href=\"{{ refund.claim_url }}\">{{ refund.claim_url }}</a>{% endif %}",
                    "Мы напишем вам снова, когда деньги будут отправлены.",
                ],
                "{{ refund.invoice_url }}",
                "Открыть счёт",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("№{{ refund.invoice_id }} հաշվի գումարի վերադարձը ընթացքում է | {{ site.name }}", new SeededEmailCopy(
                "hy",
                "Ձեր գումարի վերադարձը ընթացքում է",
                [
                    "Մենք սկսել ենք {{ refund.amount }} {{ refund.currency }} գումարի վերադարձ №{{ refund.invoice_id }} հաշվի համար։ Վճարային մատակարարը դեռ չի փոխանցել այն։",
                    "{% if refund.has_claim_url %}Այն ստանալու համար բացեք հղումը՝ <a href=\"{{ refund.claim_url }}\">{{ refund.claim_url }}</a>{% endif %}",
                    "Գումարը ուղարկելուց հետո մենք կրկին կգրենք ձեզ։",
                ],
                "{{ refund.invoice_url }}",
                "Դիտել հաշիվը",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Ihre Erstattung für Rechnung Nr. {{ refund.invoice_id }} ist unterwegs | {{ site.name }}", new SeededEmailCopy(
                "de",
                "Ihre Erstattung ist unterwegs",
                [
                    "Wir haben eine Erstattung von {{ refund.amount }} {{ refund.currency }} für Rechnung Nr. {{ refund.invoice_id }} veranlasst. Der Zahlungsanbieter hat sie noch nicht ausgezahlt.",
                    "{% if refund.has_claim_url %}Um sie zu erhalten, öffnen Sie diesen Link: <a href=\"{{ refund.claim_url }}\">{{ refund.claim_url }}</a>{% endif %}",
                    "Wir schreiben Ihnen erneut, sobald das Geld gesendet wurde.",
                ],
                "{{ refund.invoice_url }}",
                "Rechnung ansehen",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Su reembolso de la factura n.º {{ refund.invoice_id }} está en camino | {{ site.name }}", new SeededEmailCopy(
                "es",
                "Su reembolso está en camino",
                [
                    "Hemos iniciado un reembolso de {{ refund.amount }} {{ refund.currency }} de la factura n.º {{ refund.invoice_id }}. El proveedor de pago aún no lo ha abonado.",
                    "{% if refund.has_claim_url %}Para recibirlo, abra este enlace: <a href=\"{{ refund.claim_url }}\">{{ refund.claim_url }}</a>{% endif %}",
                    "Le escribiremos de nuevo cuando se haya enviado el dinero.",
                ],
                "{{ refund.invoice_url }}",
                "Ver factura",
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>The email that a refund was paid out, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Completed() => EmailTemplateSeeding.Branded(
        CompletedSlug,
        "Sent to the client when a refund that was waiting for the payment provider has been paid out.",
        [
            new SeededEmailVersion("Your refund for invoice #{{ refund.invoice_id }} was sent | {{ site.name }}", new SeededEmailCopy(
                "en",
                "Your refund was sent",
                [
                    "The refund of {{ refund.amount }} {{ refund.currency }} for invoice #{{ refund.invoice_id }} has been paid out by the payment provider.",
                ],
                "{{ refund.invoice_url }}",
                "View invoice",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Возврат по счёту №{{ refund.invoice_id }} выплачен | {{ site.name }}", new SeededEmailCopy(
                "ru",
                "Ваш возврат выплачен",
                [
                    "Платёжный провайдер выплатил возврат {{ refund.amount }} {{ refund.currency }} по счёту №{{ refund.invoice_id }}.",
                ],
                "{{ refund.invoice_url }}",
                "Открыть счёт",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("№{{ refund.invoice_id }} հաշվի գումարի վերադարձը փոխանցվել է | {{ site.name }}", new SeededEmailCopy(
                "hy",
                "Ձեր գումարի վերադարձը փոխանցվել է",
                [
                    "Վճարային մատակարարը փոխանցել է {{ refund.amount }} {{ refund.currency }} գումարի վերադարձը №{{ refund.invoice_id }} հաշվի համար։",
                ],
                "{{ refund.invoice_url }}",
                "Դիտել հաշիվը",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Ihre Erstattung für Rechnung Nr. {{ refund.invoice_id }} wurde gesendet | {{ site.name }}", new SeededEmailCopy(
                "de",
                "Ihre Erstattung wurde gesendet",
                [
                    "Der Zahlungsanbieter hat die Erstattung von {{ refund.amount }} {{ refund.currency }} für Rechnung Nr. {{ refund.invoice_id }} ausgezahlt.",
                ],
                "{{ refund.invoice_url }}",
                "Rechnung ansehen",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Su reembolso de la factura n.º {{ refund.invoice_id }} fue enviado | {{ site.name }}", new SeededEmailCopy(
                "es",
                "Su reembolso fue enviado",
                [
                    "El proveedor de pago ha abonado el reembolso de {{ refund.amount }} {{ refund.currency }} de la factura n.º {{ refund.invoice_id }}.",
                ],
                "{{ refund.invoice_url }}",
                "Ver factura",
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>The email that a refund was not paid out, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Failed() => EmailTemplateSeeding.Branded(
        FailedSlug,
        "Sent to the client when a refund that was waiting for the payment provider ended without a payout (it expired or was declined), so no money was sent.",
        [
            new SeededEmailVersion("Your refund for invoice #{{ refund.invoice_id }} was not completed | {{ site.name }}", new SeededEmailCopy(
                "en",
                "Your refund was not completed",
                [
                    "The refund of {{ refund.amount }} {{ refund.currency }} for invoice #{{ refund.invoice_id }} ended without a payout, so no money was sent.",
                    "Please contact our support and we will arrange the refund again.",
                ],
                "{{ refund.invoice_url }}",
                "View invoice",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Возврат по счёту №{{ refund.invoice_id }} не выполнен | {{ site.name }}", new SeededEmailCopy(
                "ru",
                "Ваш возврат не выполнен",
                [
                    "Возврат {{ refund.amount }} {{ refund.currency }} по счёту №{{ refund.invoice_id }} завершился без выплаты, деньги не были отправлены.",
                    "Пожалуйста, свяжитесь с поддержкой, и мы оформим возврат заново.",
                ],
                "{{ refund.invoice_url }}",
                "Открыть счёт",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("№{{ refund.invoice_id }} հաշվի գումարի վերադարձը չի կատարվել | {{ site.name }}", new SeededEmailCopy(
                "hy",
                "Ձեր գումարի վերադարձը չի կատարվել",
                [
                    "{{ refund.amount }} {{ refund.currency }} գումարի վերադարձը №{{ refund.invoice_id }} հաշվի համար ավարտվել է առանց փոխանցման, գումար չի ուղարկվել։",
                    "Խնդրում ենք դիմել մեր աջակցությանը, և մենք կրկին կձևակերպենք վերադարձը։",
                ],
                "{{ refund.invoice_url }}",
                "Դիտել հաշիվը",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Ihre Erstattung für Rechnung Nr. {{ refund.invoice_id }} wurde nicht abgeschlossen | {{ site.name }}", new SeededEmailCopy(
                "de",
                "Ihre Erstattung wurde nicht abgeschlossen",
                [
                    "Die Erstattung von {{ refund.amount }} {{ refund.currency }} für Rechnung Nr. {{ refund.invoice_id }} endete ohne Auszahlung, es wurde kein Geld gesendet.",
                    "Bitte wenden Sie sich an unseren Support, wir veranlassen die Erstattung erneut.",
                ],
                "{{ refund.invoice_url }}",
                "Rechnung ansehen",
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Su reembolso de la factura n.º {{ refund.invoice_id }} no se completó | {{ site.name }}", new SeededEmailCopy(
                "es",
                "Su reembolso no se completó",
                [
                    "El reembolso de {{ refund.amount }} {{ refund.currency }} de la factura n.º {{ refund.invoice_id }} terminó sin pago, por lo que no se envió dinero.",
                    "Póngase en contacto con nuestro soporte y organizaremos el reembolso de nuevo.",
                ],
                "{{ refund.invoice_url }}",
                "Ver factura",
                Note: null,
                EchoButtonUrl: false)),
        ]);
}
