using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Seeding;

/// <summary>
/// Seeds the staff alerts of the billing and provisioning jobs and of plugin changes, in every supported language, the first
/// time each is needed (the pattern of <see cref="RenewalTemplatesSeeder"/>): a runtime seed lets an
/// operator edit the copy and never overwrites the edit.
/// </summary>
public static class StaffAlertTemplatesSeeder
{
    /// <summary>Slug of the staff alert about an automatic termination that could not remove the hosting account.</summary>
    public const string ServiceTerminationFailedSlug = "service-termination-failed-admin";

    /// <summary>Slug of the staff alert about a gateway payment that stays pending for an unusual time.</summary>
    public const string GatewayPaymentStalledSlug = "gateway-payment-stalled-admin";

    /// <summary>Slug of the staff alert about a gateway payment the invoice could not record, kept on the client's balance or held.</summary>
    public const string GatewayPaymentCreditedSlug = "gateway-payment-credited-admin";

    /// <summary>Slug of the staff alert about a gateway payment reported as paid with no reference to record it under.</summary>
    public const string GatewayPaymentWithoutReferenceSlug = "gateway-payment-without-reference-admin";

    /// <summary>Slug of the staff alert about a gateway payment reported as no longer paid after the invoice was settled through it.</summary>
    public const string GatewayPaymentReversedSlug = "gateway-payment-reversed-admin";

    /// <summary>Slug of the staff alert about a reversed payment whose credited surplus the client's balance no longer fully holds.</summary>
    public const string GatewayReversalSurplusShortfallSlug = "gateway-reversal-surplus-shortfall-admin";

    /// <summary>Slug of the staff alert about a gateway refund the gateway paid out but the invoice refused to record.</summary>
    public const string PendingGatewayRefundAttentionSlug = "pending-gateway-refund-attention-admin";

    /// <summary>Slug of the staff alert about a gateway refund still waiting for its payout after an unusual time.</summary>
    public const string PendingGatewayRefundOverdueSlug = "pending-gateway-refund-overdue-admin";

    /// <summary>Slug of the staff alert about a plugin change the host applied in the background and that has ended.</summary>
    public const string PluginChangeEndedSlug = "plugin-change-ended-admin";

    /// <summary>Adds whichever language version of the staff alerts is missing.</summary>
    /// <param name="context">Data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once every version exists.</returns>
    public static Task EnsureSeededAsync(IHostpanelDbContext context, CancellationToken ct)
    {
        return EmailTemplateSeeding.AddMissingAsync(
            context,
            [.. ServiceTerminationFailed(), .. GatewayPaymentStalled(), .. GatewayPaymentCredited(), .. GatewayPaymentWithoutReference(), .. GatewayPaymentReversed(), .. GatewayReversalSurplusShortfall(), .. PluginChangeEnded(), .. PendingGatewayRefundAttention(), .. PendingGatewayRefundOverdue()],
            ct);
    }

    /// <summary>The staff alert about a termination that could not remove the hosting account, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> ServiceTerminationFailed() => EmailTemplateSeeding.Branded(
        ServiceTerminationFailedSlug,
        "Sent to staff when an automatic termination could not remove the hosting account; the service stays as it was and the next run retries it.",
        [
            new SeededEmailVersion("Service termination failed: service #{{ service.id }}", new SeededEmailCopy(
                "en",
                "Service termination failed",
                ["Service #{{ service.id }} could not be terminated automatically, so its hosting account was not removed. The next run retries it. Reason: {{ reason }}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Не удалось завершить услугу №{{ service.id }}", new SeededEmailCopy(
                "ru",
                "Не удалось завершить услугу",
                ["Услугу №{{ service.id }} не удалось завершить автоматически, поэтому её аккаунт хостинга не удалён. Следующий запуск повторит попытку. Причина: {{ reason }}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Ծառայության դադարեցումը ձախողվեց՝ №{{ service.id }}", new SeededEmailCopy(
                "hy",
                "Ծառայության դադարեցումը ձախողվեց",
                ["№{{ service.id }} ծառայությունը չհաջողվեց ավտոմատ դադարեցնել, ուստի նրա հոստինգ հաշիվը չհեռացվեց։ Հաջորդ գործարկումը կփորձի կրկին։ Պատճառ՝ {{ reason }}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Dienstbeendigung fehlgeschlagen: Dienst Nr. {{ service.id }}", new SeededEmailCopy(
                "de",
                "Dienstbeendigung fehlgeschlagen",
                ["Der Dienst Nr. {{ service.id }} konnte nicht automatisch beendet werden, daher wurde sein Hosting-Konto nicht entfernt. Der nächste Lauf versucht es erneut. Grund: {{ reason }}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Error al finalizar el servicio n.º {{ service.id }}", new SeededEmailCopy(
                "es",
                "Error al finalizar el servicio",
                ["El servicio n.º {{ service.id }} no se pudo finalizar automáticamente, por lo que su cuenta de hosting no fue eliminada. La próxima ejecución lo reintentará. Motivo: {{ reason }}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>The staff alert about a gateway payment pending for an unusual time, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> GatewayPaymentStalled() => EmailTemplateSeeding.Branded(
        GatewayPaymentStalledSlug,
        "Sent to staff once per payment session when a gateway payment is still pending after an unusual time.",
        [
            new SeededEmailVersion("Payment still pending: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Payment still pending",
                ["The {{ module }} payment for invoice #{{ invoice.id }} (client #{{ client.id }}) has been pending for {{ pending_hours }} hours. The system keeps asking the gateway until it gives a final answer."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Платёж всё ещё в обработке: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Платёж всё ещё в обработке",
                ["Платёж {{ module }} по счёту №{{ invoice.id }} (клиент №{{ client.id }}) в обработке уже {{ pending_hours }} ч. Система продолжает опрашивать шлюз, пока он не даст окончательный ответ."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Վճարումը դեռ սպասման մեջ է՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Վճարումը դեռ սպասման մեջ է",
                ["№{{ invoice.id }} հաշվի {{ module }} վճարումը (հաճախորդ №{{ client.id }}) սպասման մեջ է արդեն {{ pending_hours }} ժամ։ Համակարգը շարունակում է հարցում անել դարպասին, մինչև այն վերջնական պատասխան տա։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Zahlung weiterhin ausstehend: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Zahlung weiterhin ausstehend",
                ["Die {{ module }}-Zahlung für Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}) ist seit {{ pending_hours }} Stunden ausstehend. Das System fragt das Gateway weiter ab, bis es eine endgültige Antwort liefert."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago aún pendiente: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Pago aún pendiente",
                ["El pago de {{ module }} de la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}) lleva {{ pending_hours }} horas pendiente. El sistema sigue consultando la pasarela hasta que dé una respuesta definitiva."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>
    /// The staff alert about a gateway payment the invoice could not record, one version per language.
    /// One template covers both outcomes: the money is on the client's balance, or it is held for an operator.
    /// </summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> GatewayPaymentCredited() => EmailTemplateSeeding.Branded(
        GatewayPaymentCreditedSlug,
        "Sent to staff once when a gateway payment took money its invoice could not record: the part above what was due, or all of it when the invoice was already settled or closed.",
        [
            new SeededEmailVersion("Gateway payment not recorded on invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Gateway payment not recorded on the invoice",
                ["The {{ module }} payment {{ reference }} for invoice #{{ invoice.id }} (client #{{ client.id }}) took {{ amount }} {{ currency }} that the invoice could not record. {% if credited %}The amount was added to the client's credit balance.{% else %}The amount could not be credited and is held for an operator to resolve.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Платёж через шлюз не записан по счёту №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Платёж через шлюз не записан по счёту",
                ["Платёж {{ module }} {{ reference }} по счёту №{{ invoice.id }} (клиент №{{ client.id }}) принёс {{ amount }} {{ currency }}, которые счёт не смог записать. {% if credited %}Сумма добавлена на кредитный баланс клиента.{% else %}Сумму не удалось зачислить, она удержана до решения оператора.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Դարպասի վճարումը չի գրանցվել №{{ invoice.id }} հաշվում", new SeededEmailCopy(
                "hy",
                "Դարպասի վճարումը չի գրանցվել հաշվում",
                ["№{{ invoice.id }} հաշվի {{ module }} {{ reference }} վճարումը (հաճախորդ №{{ client.id }}) ստացել է {{ amount }} {{ currency }}, որը հաշիվը չկարողացավ գրանցել։ {% if credited %}Գումարը ավելացվել է հաճախորդի վարկային մնացորդին։{% else %}Գումարը հնարավոր չեղավ ավելացնել մնացորդին, այն պահվում է օպերատորի որոշման համար։{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Gateway-Zahlung nicht auf Rechnung Nr. {{ invoice.id }} verbucht", new SeededEmailCopy(
                "de",
                "Gateway-Zahlung nicht auf der Rechnung verbucht",
                ["Die {{ module }}-Zahlung {{ reference }} für Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}) hat {{ amount }} {{ currency }} eingebracht, die die Rechnung nicht verbuchen konnte. {% if credited %}Der Betrag wurde dem Guthaben des Kunden gutgeschrieben.{% else %}Der Betrag konnte nicht gutgeschrieben werden und wird bis zur Klärung durch einen Mitarbeiter zurückgehalten.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago de pasarela no registrado en la factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Pago de pasarela no registrado en la factura",
                ["El pago de {{ module }} {{ reference }} de la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}) recibió {{ amount }} {{ currency }} que la factura no pudo registrar. {% if credited %}El importe se añadió al saldo de crédito del cliente.{% else %}El importe no se pudo abonar y queda retenido hasta que un operador lo resuelva.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>
    /// The staff alert about a gateway payment reported as paid with no reference to record it under, one
    /// version per language. The amount is printed only when the gateway reported one.
    /// </summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> GatewayPaymentWithoutReference() => EmailTemplateSeeding.Branded(
        GatewayPaymentWithoutReferenceSlug,
        "Sent to staff once per payment session when a gateway reports a payment as paid but no reference exists to record it under, so nothing was recorded or credited.",
        [
            new SeededEmailVersion("Paid gateway payment without a reference: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Paid gateway payment without a reference",
                ["The {{ module }} gateway reports a payment{% if amount %} of {{ amount }} {{ currency }}{% endif %} as paid for invoice #{{ invoice.id }} (client #{{ client.id }}), but it carries no payment reference. Nothing was recorded or credited, because the payment could not be told apart from another. An operator has to find it at the gateway and record it by hand."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Оплата через шлюз без идентификатора платежа: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Оплата через шлюз без идентификатора платежа",
                ["Шлюз {{ module }} сообщает об оплате{% if amount %} на {{ amount }} {{ currency }}{% endif %} по счёту №{{ invoice.id }} (клиент №{{ client.id }}), но шлюз не передал идентификатор платежа. Ничего не записано и не зачислено, потому что платёж нельзя отличить от другого. Оператору нужно найти его в шлюзе и записать вручную."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Վճարված դարպասի վճարում առանց վճարման նույնացուցիչի՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Վճարված դարպասի վճարում առանց վճարման նույնացուցիչի",
                ["{{ module }} դարպասը №{{ invoice.id }} հաշվի (հաճախորդ №{{ client.id }}) համար հայտնում է վճարման մասին{% if amount %}՝ {{ amount }} {{ currency }}{% endif %}, բայց վճարման նույնացուցիչ չի փոխանցվել։ Ոչինչ չի գրանցվել և չի ավելացվել մնացորդին, քանի որ վճարումը հնարավոր չէ տարբերել մյուսից։ Օպերատորը պետք է գտնի այն դարպասում և գրանցի ձեռքով։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Bezahlte Gateway-Zahlung ohne Referenz: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Bezahlte Gateway-Zahlung ohne Referenz",
                ["Das Gateway {{ module }} meldet eine Zahlung{% if amount %} über {{ amount }} {{ currency }}{% endif %} als bezahlt für Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}), liefert aber keine Zahlungsreferenz. Es wurde nichts verbucht oder gutgeschrieben, da sich die Zahlung nicht von einer anderen unterscheiden ließ. Ein Mitarbeiter muss sie im Gateway suchen und manuell verbuchen."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago de pasarela abonado sin referencia: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Pago de pasarela abonado sin referencia",
                ["La pasarela {{ module }} informa de un pago{% if amount %} de {{ amount }} {{ currency }}{% endif %} como abonado para la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}), pero no incluye referencia de pago. No se registró ni abonó nada, porque el pago no se pudo distinguir de otro. Un operador debe localizarlo en la pasarela y registrarlo manualmente."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>
    /// The staff alert about a gateway payment reported as no longer paid after the invoice was settled through it, one
    /// version per language. With <c>invoice_reopened</c> it says the host recorded the reversal and reopened the invoice;
    /// without it, that nothing was changed on the invoice or the ledger. Copy already stored is moved to this text by the
    /// <c>UpdateGatewayPaymentReversedTemplate</c> migration, which must be kept in step with any change here.
    /// </summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> GatewayPaymentReversed() => EmailTemplateSeeding.Branded(
        GatewayPaymentReversedSlug,
        "Sent to staff once per payment session when a gateway reports the payment an invoice was settled through as no longer paid. When the gateway confirmed a reversal the invoice was reopened; otherwise the invoice and the ledger are left as they were.",
        [
            new SeededEmailVersion("Gateway payment reported as reversed: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Gateway payment reported as reversed",
                ["{% if invoice_reopened %}The {{ module }} gateway reported the payment of invoice #{{ invoice.id }} (client #{{ client.id }}) as reversed: it failed after confirmation or was charged back. The reversal was recorded and the invoice was reopened, so the client owes the amount again. Check the payment at the gateway if the client disputes it.{% else %}The {{ module }} gateway no longer reports the payment of invoice #{{ invoice.id }} (client #{{ client.id }}) as paid. It may have been refunded, reversed or charged back at the gateway. The invoice and the ledger were not changed. An operator has to check the payment at the gateway and, if the money went back, record the refund.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Платёж через шлюз отмечен как возвращённый: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Платёж через шлюз отмечен как возвращённый",
                ["{% if invoice_reopened %}Шлюз {{ module }} сообщил, что платёж по счёту №{{ invoice.id }} (клиент №{{ client.id }}) отменён: он не прошёл после подтверждения или был оспорен. Отмена записана, счёт снова открыт, и клиент снова должен эту сумму. Если клиент оспаривает отмену, проверьте платёж в шлюзе.{% else %}Шлюз {{ module }} больше не сообщает об оплате по счёту №{{ invoice.id }} (клиент №{{ client.id }}). Платёж мог быть возвращён, отменён или оспорен в шлюзе. Счёт и учёт платежей не менялись. Оператору нужно проверить платёж в шлюзе и, если деньги вернулись, записать возврат.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Դարպասի վճարումը նշված է որպես հետ վերադարձված՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Դարպասի վճարումը նշված է որպես հետ վերադարձված",
                ["{% if invoice_reopened %}{{ module }} դարպասը հայտնեց, որ №{{ invoice.id }} հաշվի (հաճախորդ №{{ client.id }}) վճարումը չեղարկվել է՝ այն ձախողվել է հաստատումից հետո կամ վիճարկվել է։ Չեղարկումը գրանցվել է, և հաշիվը վերաբացվել է, ուստի հաճախորդը կրկին պարտք է այդ գումարը։ Եթե հաճախորդը վիճարկում է չեղարկումը, ստուգեք վճարումը դարպասում։{% else %}{{ module }} դարպասն այլևս չի հայտնում №{{ invoice.id }} հաշվի (հաճախորդ №{{ client.id }}) վճարման մասին։ Վճարումը կարող էր հետ վերադարձվել, չեղարկվել կամ վիճարկվել դարպասում։ Հաշիվը և վճարումների հաշվառումը չեն փոխվել։ Օպերատորը պետք է ստուգի վճարումը դարպասում և, եթե գումարը վերադարձվել է, գրանցի վերադարձը։{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Gateway-Zahlung als zurückgebucht gemeldet: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Gateway-Zahlung als zurückgebucht gemeldet",
                ["{% if invoice_reopened %}Das Gateway {{ module }} hat die Zahlung der Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}) als rückgängig gemeldet: Sie ist nach der Bestätigung fehlgeschlagen oder wurde zurückgebucht. Die Rückbuchung wurde verbucht und die Rechnung wieder geöffnet; der Kunde schuldet den Betrag erneut. Prüfen Sie die Zahlung im Gateway, falls der Kunde widerspricht.{% else %}Das Gateway {{ module }} meldet die Zahlung der Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}) nicht mehr als bezahlt. Sie wurde möglicherweise im Gateway erstattet, storniert oder zurückgebucht. Rechnung und Buchungen wurden nicht geändert. Ein Mitarbeiter muss die Zahlung im Gateway prüfen und die Erstattung verbuchen, falls das Geld zurückgeflossen ist.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago de pasarela notificado como revertido: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Pago de pasarela notificado como revertido",
                ["{% if invoice_reopened %}La pasarela {{ module }} informó de que el pago de la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}) se revirtió: falló tras la confirmación o se devolvió por contracargo. La reversión se registró y la factura se reabrió, así que el cliente vuelve a deber el importe. Compruebe el pago en la pasarela si el cliente lo discute.{% else %}La pasarela {{ module }} ya no informa del pago de la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}) como abonado. Puede haberse reembolsado, revertido o devuelto en la pasarela. La factura y el libro de movimientos no se modificaron. Un operador debe comprobar el pago en la pasarela y, si el dinero se devolvió, registrar el reembolso.{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>
    /// The staff alert about a reversed gateway payment whose part beyond the invoice had gone to the client's balance and
    /// could not all be taken back off it, one version per language.
    /// </summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> GatewayReversalSurplusShortfall() => EmailTemplateSeeding.Branded(
        GatewayReversalSurplusShortfallSlug,
        "Sent to staff once when a gateway reverses a payment that had taken more than its invoice owed, and the client's credit balance no longer holds all of the part beyond the invoice, so staff settle the rest with the client.",
        [
            new SeededEmailVersion("Reversed payment not fully recovered from credit: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Reversed payment not fully recovered from credit",
                ["The {{ module }} gateway reversed the payment of invoice #{{ invoice.id }} (client #{{ client.id }}). The payment had taken more than the invoice owed and the rest went to the client's credit balance. {{ taken_from_credit }} {{ currency }} of it was taken back off the balance, but {{ shortfall }} {{ currency }} could not be, because the balance no longer holds it. The invoice was reopened. An operator has to settle the {{ shortfall }} {{ currency }} with the client."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Отменённый платёж не полностью возвращён с баланса: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Отменённый платёж не полностью возвращён с баланса",
                ["Шлюз {{ module }} отменил платёж по счёту №{{ invoice.id }} (клиент №{{ client.id }}). Платёж превышал сумму счёта, и остаток был зачислен на кредитный баланс клиента. С баланса списано {{ taken_from_credit }} {{ currency }}, но {{ shortfall }} {{ currency }} списать не удалось, так как на балансе их больше нет. Счёт снова открыт. Оператору нужно урегулировать {{ shortfall }} {{ currency }} с клиентом."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Չեղարկված վճարումը ամբողջությամբ չի վերադարձվել մնացորդից՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Չեղարկված վճարումը ամբողջությամբ չի վերադարձվել մնացորդից",
                ["{{ module }} դարպասը չեղարկեց №{{ invoice.id }} հաշվի (հաճախորդ №{{ client.id }}) վճարումը։ Վճարումը գերազանցում էր հաշվի գումարը, և մնացորդը ավելացվել էր հաճախորդի վարկային մնացորդին։ Մնացորդից հանվել է {{ taken_from_credit }} {{ currency }}, բայց {{ shortfall }} {{ currency }} հնարավոր չեղավ հանել, քանի որ մնացորդում այն այլևս չկա։ Հաշիվը վերաբացվել է։ Օպերատորը պետք է կարգավորի {{ shortfall }} {{ currency }}-ը հաճախորդի հետ։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Rückgebuchte Zahlung nicht vollständig vom Guthaben zurückgeholt: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Rückgebuchte Zahlung nicht vollständig vom Guthaben zurückgeholt",
                ["Das Gateway {{ module }} hat die Zahlung der Rechnung Nr. {{ invoice.id }} (Kunde Nr. {{ client.id }}) zurückgebucht. Die Zahlung war höher als der Rechnungsbetrag, der Rest ging auf das Guthaben des Kunden. {{ taken_from_credit }} {{ currency }} davon wurden vom Guthaben zurückgeholt, {{ shortfall }} {{ currency }} jedoch nicht, weil das Guthaben sie nicht mehr enthält. Die Rechnung wurde wieder geöffnet. Ein Mitarbeiter muss die {{ shortfall }} {{ currency }} mit dem Kunden klären."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Pago revertido no recuperado por completo del saldo: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Pago revertido no recuperado por completo del saldo",
                ["La pasarela {{ module }} revirtió el pago de la factura n.º {{ invoice.id }} (cliente n.º {{ client.id }}). El pago superaba el importe de la factura y el resto se abonó al saldo de crédito del cliente. Se retiraron {{ taken_from_credit }} {{ currency }} del saldo, pero {{ shortfall }} {{ currency }} no se pudieron retirar porque el saldo ya no los contiene. La factura se reabrió. Un operador debe resolver los {{ shortfall }} {{ currency }} con el cliente."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>
    /// The staff alert about a plugin change the host applied in the background and that has ended, one version per language.
    /// One template covers both outcomes: the new version is loaded and running, or it could not be loaded and the previous
    /// version was restored (or, for a new install, the plugin was left uninstalled).
    /// </summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> PluginChangeEnded() => EmailTemplateSeeding.Branded(
        PluginChangeEndedSlug,
        "Sent to staff when a plugin change the host applied in the background has ended: the new version is loaded and running, or it could not be loaded and the previous version was restored or the plugin was left uninstalled.",
        [
            new SeededEmailVersion("Plugin {{ plugin_id }}: {% if applied %}loaded and running{% else %}change failed{% endif %}", new SeededEmailCopy(
                "en",
                "Plugin change finished",
                ["The change of plugin {{ plugin_id }} to version {{ to_version }}{% if from_version %} (it ran version {{ from_version }}){% endif %} has ended. {% if applied %}The new version is loaded and running.{% else %}The new version could not be loaded: {{ error }}. {% if restored_version %}Version {{ restored_version }} was restored and is running.{% else %}The plugin is not installed.{% endif %}{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Плагин {{ plugin_id }}: {% if applied %}загружен и работает{% else %}изменение не удалось{% endif %}", new SeededEmailCopy(
                "ru",
                "Изменение плагина завершено",
                ["Изменение плагина {{ plugin_id }} до версии {{ to_version }}{% if from_version %} (работала версия {{ from_version }}){% endif %} завершено. {% if applied %}Новая версия загружена и работает.{% else %}Новую версию не удалось загрузить: {{ error }}. {% if restored_version %}Версия {{ restored_version }} восстановлена и работает.{% else %}Плагин не установлен.{% endif %}{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Պլագին {{ plugin_id }}՝ {% if applied %}բեռնված է և աշխատում է{% else %}փոփոխությունը ձախողվեց{% endif %}", new SeededEmailCopy(
                "hy",
                "Պլագինի փոփոխությունն ավարտվեց",
                ["{{ plugin_id }} պլագինի փոփոխությունը մինչև {{ to_version }} տարբերակն ավարտվեց{% if from_version %} (աշխատում էր {{ from_version }} տարբերակը){% endif %}։ {% if applied %}Նոր տարբերակը բեռնված է և աշխատում է։{% else %}Նոր տարբերակը չհաջողվեց բեռնել՝ {{ error }}։ {% if restored_version %}{{ restored_version }} տարբերակը վերականգնվել է և աշխատում է։{% else %}Պլագինը տեղադրված չէ։{% endif %}{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Plugin {{ plugin_id }}: {% if applied %}geladen und aktiv{% else %}Änderung fehlgeschlagen{% endif %}", new SeededEmailCopy(
                "de",
                "Plugin-Änderung abgeschlossen",
                ["Die Änderung des Plugins {{ plugin_id }} auf Version {{ to_version }}{% if from_version %} (es lief Version {{ from_version }}){% endif %} ist abgeschlossen. {% if applied %}Die neue Version ist geladen und aktiv.{% else %}Die neue Version konnte nicht geladen werden: {{ error }}. {% if restored_version %}Version {{ restored_version }} wurde wiederhergestellt und läuft.{% else %}Das Plugin ist nicht installiert.{% endif %}{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Plugin {{ plugin_id }}: {% if applied %}cargado y en funcionamiento{% else %}cambio fallido{% endif %}", new SeededEmailCopy(
                "es",
                "Cambio de plugin finalizado",
                ["El cambio del plugin {{ plugin_id }} a la versión {{ to_version }}{% if from_version %} (funcionaba la versión {{ from_version }}){% endif %} ha finalizado. {% if applied %}La nueva versión está cargada y en funcionamiento.{% else %}La nueva versión no se pudo cargar: {{ error }}. {% if restored_version %}Se restauró la versión {{ restored_version }} y está en funcionamiento.{% else %}El plugin no está instalado.{% endif %}{% endif %}"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>The staff alert about a paid-out gateway refund the invoice refused to record, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> PendingGatewayRefundAttention() => EmailTemplateSeeding.Branded(
        PendingGatewayRefundAttentionSlug,
        "Sent to staff when a gateway paid out a refund that the invoice could not record; the amount stays reserved until staff resolve it.",
        [
            new SeededEmailVersion("Refund needs attention: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Refund needs attention",
                ["The {{ module }} gateway paid out a refund of {{ amount }} for invoice #{{ invoice.id }}, but the invoice could not record it: {{ reason }}. The amount stays reserved and the refund is not retried. Record it by hand once the invoice can take it, or correct the invoice."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Возврат требует внимания: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Возврат требует внимания",
                ["Шлюз {{ module }} выплатил возврат {{ amount }} по счёту №{{ invoice.id }}, но счёт не смог его записать: {{ reason }}. Сумма остаётся зарезервированной, повторных попыток не будет. Запишите возврат вручную, когда счёт сможет его принять, или исправьте счёт."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Վերադարձը պահանջում է ուշադրություն՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Վերադարձը պահանջում է ուշադրություն",
                ["{{ module }} դարպասը վճարել է {{ amount }} վերադարձը №{{ invoice.id }} հաշվի համար, բայց հաշիվը չկարողացավ այն գրանցել՝ {{ reason }}։ Գումարը մնում է ամրագրված, և վերադարձը կրկին չի փորձվի։ Գրանցեք այն ձեռքով, երբ հաշիվը կկարողանա ընդունել, կամ ուղղեք հաշիվը։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Erstattung erfordert Aufmerksamkeit: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Erstattung erfordert Aufmerksamkeit",
                ["Das Gateway {{ module }} hat eine Erstattung von {{ amount }} für Rechnung Nr. {{ invoice.id }} ausgezahlt, aber die Rechnung konnte sie nicht erfassen: {{ reason }}. Der Betrag bleibt reserviert und die Erstattung wird nicht erneut versucht. Erfassen Sie sie manuell, sobald die Rechnung sie annehmen kann, oder korrigieren Sie die Rechnung."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Reembolso que requiere atención: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Reembolso que requiere atención",
                ["La pasarela {{ module }} pagó un reembolso de {{ amount }} de la factura n.º {{ invoice.id }}, pero la factura no pudo registrarlo: {{ reason }}. El importe sigue reservado y el reembolso no se reintenta. Regístrelo a mano cuando la factura pueda aceptarlo, o corrija la factura."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);

    /// <summary>The staff alert about a gateway refund pending for an unusual time, one version per language.</summary>
    /// <returns>The versions.</returns>
    private static IReadOnlyList<EmailTemplate> PendingGatewayRefundOverdue() => EmailTemplateSeeding.Branded(
        PendingGatewayRefundOverdueSlug,
        "Sent to staff once per refund when a gateway refund is still waiting for its payout after an unusual time.",
        [
            new SeededEmailVersion("Refund still pending: invoice #{{ invoice.id }}", new SeededEmailCopy(
                "en",
                "Refund still pending",
                ["A {{ module }} refund of {{ amount }} for invoice #{{ invoice.id }} has been waiting for its payout for {{ pending_hours }} hours. The system keeps asking the gateway; check the refund with the gateway or the payee."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Возврат всё ещё ожидает: счёт №{{ invoice.id }}", new SeededEmailCopy(
                "ru",
                "Возврат всё ещё ожидает",
                ["Возврат {{ module }} на {{ amount }} по счёту №{{ invoice.id }} ожидает выплаты уже {{ pending_hours }} ч. Система продолжает опрашивать шлюз; проверьте возврат у шлюза или получателя."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Վերադարձը դեռ սպասման մեջ է՝ հաշիվ №{{ invoice.id }}", new SeededEmailCopy(
                "hy",
                "Վերադարձը դեռ սպասման մեջ է",
                ["№{{ invoice.id }} հաշվի {{ amount }} {{ module }} վերադարձը վճարման է սպասում արդեն {{ pending_hours }} ժամ։ Համակարգը շարունակում է հարցում անել դարպասին․ ստուգեք վերադարձը դարպասի կամ ստացողի մոտ։"],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Erstattung weiterhin ausstehend: Rechnung Nr. {{ invoice.id }}", new SeededEmailCopy(
                "de",
                "Erstattung weiterhin ausstehend",
                ["Eine {{ module }}-Erstattung von {{ amount }} für Rechnung Nr. {{ invoice.id }} wartet seit {{ pending_hours }} Stunden auf ihre Auszahlung. Das System fragt das Gateway weiter ab; prüfen Sie die Erstattung beim Gateway oder beim Empfänger."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
            new SeededEmailVersion("Reembolso aún pendiente: factura n.º {{ invoice.id }}", new SeededEmailCopy(
                "es",
                "Reembolso aún pendiente",
                ["Un reembolso {{ module }} de {{ amount }} de la factura n.º {{ invoice.id }} lleva {{ pending_hours }} horas esperando su pago. El sistema sigue consultando la pasarela; compruebe el reembolso con la pasarela o el beneficiario."],
                ButtonUrl: null,
                ButtonText: null,
                Note: null,
                EchoButtonUrl: false)),
        ]);
}
