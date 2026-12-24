using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Seeding;

/// <summary>
/// Seeds the three service lifecycle emails (suspended, unsuspended, terminated) in every supported language the first time they
/// are needed (the pattern of <see cref="TrialTemplatesSeeder"/>): a runtime seed lets an operator edit the copy and never
/// overwrites the edit. The German and Spanish copy is machine translated, pending native review.
/// </summary>
public static class ServiceLifecycleTemplatesSeeder
{
    /// <summary>Slug of the email that tells a service was suspended.</summary>
    public const string SuspendedSlug = "service-suspended";

    /// <summary>Slug of the email that tells a service is active again.</summary>
    public const string UnsuspendedSlug = "service-unsuspended";

    /// <summary>Slug of the email that tells a service was terminated.</summary>
    public const string TerminatedSlug = "service-terminated";

    /// <summary>Adds whichever language version of each template is missing.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once every version exists.</returns>
    public static Task EnsureSeededAsync(IHostpanelDbContext context, CancellationToken ct)
    {
        return EmailTemplateSeeding.AddMissingAsync(context, [.. Suspended(), .. Unsuspended(), .. Terminated()], ct);
    }

    /// <summary>The client email that tells a service was suspended, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Suspended() => EmailTemplateSeeding.Branded(
        SuspendedSlug,
        "Sent to the client when a service is suspended, by staff or automatically (overdue invoice, domain expiry). Says what to do to get it back.",
        [
            Version("Your service {{ service.product_name }} was suspended | {{ site.name }}", "en", "Your service was suspended",
                "Your service <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}has been suspended.",
                "If an invoice is overdue, pay it and the service is restored; otherwise contact support and we will help.",
                "View the service"),
            Version("Услуга {{ service.product_name }} приостановлена | {{ site.name }}", "ru", "Ваша услуга приостановлена",
                "Услуга <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}приостановлена.",
                "Если счёт просрочен, оплатите его, и услуга будет восстановлена; иначе обратитесь в поддержку.",
                "Открыть услугу"),
            Version("{{ service.product_name }} ծառայությունը կասեցվել է | {{ site.name }}", "hy", "Ձեր ծառայությունը կասեցվել է",
                "<strong>{{ service.product_name }}</strong> ծառայությունը {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}կասեցվել է։",
                "Եթե հաշիվը ժամկետանց է, վճարեք այն, և ծառայությունը կվերականգնվի. հակառակ դեպքում դիմեք աջակցությանը։",
                "Դիտել ծառայությունը"),
            Version("Ihr Dienst {{ service.product_name }} wurde gesperrt | {{ site.name }}", "de", "Ihr Dienst wurde gesperrt",
                "Ihr Dienst <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}wurde gesperrt.",
                "Ist eine Rechnung überfällig, bezahlen Sie sie und der Dienst wird wiederhergestellt; sonst wenden Sie sich an den Support.",
                "Dienst ansehen"),
            Version("Su servicio {{ service.product_name }} fue suspendido | {{ site.name }}", "es", "Su servicio fue suspendido",
                "Su servicio <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}fue suspendido.",
                "Si hay una factura vencida, págela y el servicio se restablece; si no, contacte con soporte.",
                "Ver el servicio"),
        ]);

    /// <summary>The client email that tells a service is active again, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Unsuspended() => EmailTemplateSeeding.Branded(
        UnsuspendedSlug,
        "Sent to the client when a suspended service is active again.",
        [
            Version("Your service {{ service.product_name }} is active again | {{ site.name }}", "en", "Your service is active again",
                "Your service <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}is active again.",
                "Thank you; nothing more is needed from you.",
                "View the service"),
            Version("Услуга {{ service.product_name }} снова активна | {{ site.name }}", "ru", "Ваша услуга снова активна",
                "Услуга <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}снова активна.",
                "Спасибо; от вас больше ничего не требуется.",
                "Открыть услугу"),
            Version("{{ service.product_name }} ծառայությունը կրկին ակտիվ է | {{ site.name }}", "hy", "Ձեր ծառայությունը կրկին ակտիվ է",
                "<strong>{{ service.product_name }}</strong> ծառայությունը {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}կրկին ակտիվ է։",
                "Շնորհակալություն, ձեզանից այլևս ոչինչ չի պահանջվում։",
                "Դիտել ծառայությունը"),
            Version("Ihr Dienst {{ service.product_name }} ist wieder aktiv | {{ site.name }}", "de", "Ihr Dienst ist wieder aktiv",
                "Ihr Dienst <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}ist wieder aktiv.",
                "Vielen Dank; von Ihnen ist nichts weiter nötig.",
                "Dienst ansehen"),
            Version("Su servicio {{ service.product_name }} está activo de nuevo | {{ site.name }}", "es", "Su servicio está activo de nuevo",
                "Su servicio <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}está activo de nuevo.",
                "Gracias; no necesita hacer nada más.",
                "Ver el servicio"),
        ]);

    /// <summary>The client email that tells a service was terminated, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> Terminated() => EmailTemplateSeeding.Branded(
        TerminatedSlug,
        "Sent to the client when a service is terminated, by staff or automatically (overdue, end of the billing cycle). A free trial that ends gets the trial-ended email instead.",
        [
            Version("Your service {{ service.product_name }} was terminated | {{ site.name }}", "en", "Your service was terminated",
                "Your service <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}was terminated and its data removed.",
                "You can order the product again at any time from your client area, or contact support with any question.",
                "View the service"),
            Version("Услуга {{ service.product_name }} удалена | {{ site.name }}", "ru", "Ваша услуга удалена",
                "Услуга <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}была удалена, её данные стёрты.",
                "Вы можете заказать продукт снова в личном кабинете или обратиться в поддержку.",
                "Открыть услугу"),
            Version("{{ service.product_name }} ծառայությունը դադարեցվել է | {{ site.name }}", "hy", "Ձեր ծառայությունը դադարեցվել է",
                "<strong>{{ service.product_name }}</strong> ծառայությունը {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}դադարեցվել է, և տվյալները հեռացվել են։",
                "Դուք կարող եք նորից պատվիրել ապրանքը ձեր հաճախորդի էջից կամ դիմել աջակցությանը։",
                "Դիտել ծառայությունը"),
            Version("Ihr Dienst {{ service.product_name }} wurde beendet | {{ site.name }}", "de", "Ihr Dienst wurde beendet",
                "Ihr Dienst <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}wurde beendet und seine Daten wurden entfernt.",
                "Sie können das Produkt jederzeit in Ihrem Kundenbereich erneut bestellen oder den Support kontaktieren.",
                "Dienst ansehen"),
            Version("Su servicio {{ service.product_name }} fue cancelado | {{ site.name }}", "es", "Su servicio fue cancelado",
                "Su servicio <strong>{{ service.product_name }}</strong> {% if service.domain != \"\" %}({{ service.domain }}) {% endif %}fue cancelado y sus datos eliminados.",
                "Puede pedir el producto de nuevo desde su área de cliente o contactar con soporte.",
                "Ver el servicio"),
        ]);

    /// <summary>One language version of a lifecycle email: a heading, two paragraphs and the service button.</summary>
    /// <param name="subject">The subject.</param>
    /// <param name="language">The language code.</param>
    /// <param name="heading">The heading.</param>
    /// <param name="first">The first paragraph.</param>
    /// <param name="second">The second paragraph.</param>
    /// <param name="button">The button label.</param>
    /// <returns>The version.</returns>
    private static SeededEmailVersion Version(
        string subject, string language, string heading, string first, string second, string button) =>
        new(subject, new SeededEmailCopy(
            language,
            heading,
            [first, second],
            "{{ service.service_url }}",
            button,
            Note: null,
            EchoButtonUrl: false));
}
