using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Common;

/// <summary>
/// The staff alert about a mail the relay refused for good (SMTP 5xx, a refused recipient): its slug and its seeded copy in every
/// supported language, added the first time it is needed like the other staff alerts.
/// </summary>
public static class EmailDeliveryFailedAlert
{
    /// <summary>Slug of the alert. A mail with this slug never raises an alert of its own, so a broken alert mailbox cannot loop.</summary>
    public const string Slug = "email-delivery-failed-admin";

    /// <summary>Adds whichever language version of the alert is missing.</summary>
    /// <param name="context">Data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once every version exists.</returns>
    public static Task EnsureSeededAsync(IHostpanelDbContext context, CancellationToken ct)
    {
        return EmailTemplateSeeding.AddMissingAsync(context, Versions(), ct);
    }

    /// <summary>Builds one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Versions() => EmailTemplateSeeding.Branded(
        Slug,
        "Sent to staff once when the mail relay refused a message for good (for example 5.1.1 User unknown), so it will not be retried. Resend it from the email log after fixing the cause.",
        [
            new SeededEmailVersion("Email not delivered: {{ mail_subject }}", new SeededEmailCopy(
                "en",
                "Email not delivered",
                ["The mail \"{{ mail_subject }}\" (template {{ template_slug }}) to {{ recipient }} was refused by the mail server for good (reason: {{ reason }}), so it will not be retried. Check that the address is a real mailbox or alias, fix the cause, then resend the mail from the email log."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Письмо не доставлено: {{ mail_subject }}", new SeededEmailCopy(
                "ru",
                "Письмо не доставлено",
                ["Письмо «{{ mail_subject }}» (шаблон {{ template_slug }}) для {{ recipient }} окончательно отклонено почтовым сервером (причина: {{ reason }}), повторных попыток не будет. Проверьте, что адрес — настоящий ящик или алиас, устраните причину и отправьте письмо повторно из журнала писем."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Նամակը չի առաքվել՝ {{ mail_subject }}", new SeededEmailCopy(
                "hy",
                "Նամակը չի առաքվել",
                ["«{{ mail_subject }}» նամակը ({{ template_slug }} ձևանմուշ) {{ recipient }} հասցեին փոստային սերվերը մերժեց վերջնականապես (պատճառ՝ {{ reason }}), կրկին փորձ չի արվի։ Ստուգեք, որ հասցեն իրական արկղ կամ ալիաս է, վերացրեք պատճառը և նամակը նորից ուղարկեք նամակների մատյանից։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("E-Mail nicht zugestellt: {{ mail_subject }}", new SeededEmailCopy(
                "de",
                "E-Mail nicht zugestellt",
                ["Die E-Mail „{{ mail_subject }}“ (Vorlage {{ template_slug }}) an {{ recipient }} wurde vom Mailserver endgültig abgelehnt (Grund: {{ reason }}) und wird nicht erneut versucht. Prüfen Sie, ob die Adresse ein echtes Postfach oder ein Alias ist, beheben Sie die Ursache und senden Sie die E-Mail erneut aus dem E-Mail-Protokoll."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Correo no entregado: {{ mail_subject }}", new SeededEmailCopy(
                "es",
                "Correo no entregado",
                ["El correo «{{ mail_subject }}» (plantilla {{ template_slug }}) para {{ recipient }} fue rechazado definitivamente por el servidor de correo (motivo: {{ reason }}) y no se reintentará. Compruebe que la dirección es un buzón o alias real, corrija la causa y reenvíe el correo desde el registro de correos."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);
}
