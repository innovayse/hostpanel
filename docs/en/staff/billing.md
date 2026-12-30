---
title: Invoices and payments
description: "Create and edit Hostpanel invoices, record payments, mark paid or unpaid, apply credit, refund, cancel and download PDFs."
keywords: "invoices, record payment, credit, refund, invoice pdf, invoice statuses"
---

# Invoices and payments <Label type="admin" />

<DemoLink path="/billing/invoices" />

Opening an invoice that does not exist returns `INVOICE_NOT_FOUND`.

## Invoice statuses

An invoice moves through these statuses during its life:

| Status | What puts it here |
|--------|-------------------|
| Draft | Created with "Create as Draft" |
| Unpaid | Published; payment is expected |
| Overdue | Due date passed without full payment |
| Paid | Payments cover the invoice total |
| Partially Refunded | A partial refund has been applied; the remaining paid amount can still be refunded |
| Refunded | Refunds cover everything that was paid |
| Cancelled | Voided by staff |
| Collections | Sent to a collections agency |
| Payment Pending | An online payment is awaiting confirmation from the gateway |

## The invoice list

Go to **Invoices** to see all invoices, newest first. The search box looks at the invoice number and the payment method; a `%` or `_` you type is an ordinary character. **Filters** opens a dialog with the client, the status (any of the statuses above) and the invoice date range. The client is chosen from the list, because client names are not searched. The last day of the date range is included to its end.

The search, the filters and the page stay in the address, so a reload or a shared link shows the same list, and every applied filter is a chip you can remove. The server applies them before it pages, so a match is found on any page. A page size over 100, a search longer than the limit, an unknown status or a client id that is not positive is refused instead of cut. The **Invoices** tab of a client has the same search, status and date range.

**Bulk actions (With Selected:):** Mark Paid, Mark Unpaid, Mark Cancelled, Duplicate Invoice, Delete.

## Create an invoice

Open a client, go to their **Invoices** tab, and click **+ Create Invoice**.

<Steps>
<li>

Set the **Due Date**.

</li>
<li>

Tick **Create as Draft** if the invoice should not be sent to the client yet.

</li>
<li>

Add line items: description, quantity, unit price, tax rate.

</li>
<li>

Click **Create Invoice**.

</li>
<li>

If you created a draft, click **Publish** in the draft banner when it is ready to send. Only a draft invoice can be published (`INVOICE_NOT_DRAFT`).

</li>
</Steps>

## Edit lines

On an open invoice, find **Invoice Items**:

- **Add Item**: add a new line.
- **Remove line**: remove a single line.
- **With Selected: Delete**: remove multiple lines at once.
- **Save Changes** / **Cancel Changes**: confirm or discard edits.

A removed line leaves the invoice only when you save. The total is then worked out again from the lines that are left.

An invoice cannot be edited if it has been paid, cancelled, or refunded (`INVOICE_NOT_EDITABLE`). Reducing the total below what has already been paid is also refused (`INVOICE_TOTAL_BELOW_PAID`).

## Options

On the **Options** tab you can change:

- **Invoice Date** and **Due Date**
- **Payment Method**: **None** leaves the invoice without one. The payment that settles the invoice records its own method here
- **Tax Rate**: cannot be set on a tax-exempt client's invoice (`CLIENT_TAX_EXEMPT`), nor on the invoice of a client invoiced under the reverse charge (`CLIENT_REVERSE_CHARGE_APPLIES`)

## Record a payment

On an unpaid or overdue invoice, open the **Add Payment** tab.

<Steps>
<li>

Enter the **Date**, **Amount**, **Payment Method**, **Transaction Fees** (optional), and **Transaction ID** (optional).

</li>
<li>

Click **Add Payment**.

</li>
</Steps>

A partial payment (less than the amount due) leaves the invoice open with a lower balance. The invoice becomes Paid once payments cover the total in full.

Overpayment is refused (`INVOICE_PAYMENT_EXCEEDS_DUE`).

The Add Payment tab is blocked when:
- The invoice has not been published yet ("Publish the invoice before adding payments.")
- The invoice is cancelled or already paid (`INVOICE_NOT_PAYABLE`)

## Mark Paid

**Mark Paid** closes the invoice without recording a payment. It is only available when nothing is owed. If money is still due, the panel shows `INVOICE_AMOUNT_STILL_DUE`.

<Callout type="note">
Mark Paid does not record a payment transaction. Use Add Payment to keep an accurate payment record.
</Callout>

## Mark Unpaid

**Mark Unpaid** reopens a Paid invoice. It is only available when the invoice is Paid and has no recorded payments (`INVOICE_HAS_PAYMENTS` if a payment is on record, remove the payment first).

## Credit

The client's credit balance is shown on their Summary page.

- **Add Credit to Invoice**: applies credit from the client's balance toward this invoice.
- **Remove Credit from Invoice**: returns the credit to the client's balance.

Limits:
- Cannot apply more credit than the client's balance (`CLIENT_CREDIT_INSUFFICIENT`).
- Cannot apply more credit than the invoice still owes (`INVOICE_CREDIT_EXCEEDS_DUE`).
- Credit can only be applied to Draft, Unpaid, or Overdue invoices.

<Callout type="tip">
Credit is applied automatically to renewal invoices when the <code>billing.renewal.auto_apply_credit</code> setting is enabled. It is applied to renewal invoices only; every other invoice takes credit when staff or the client apply it.
</Callout>

A client can also apply credit to their own unpaid invoice from the invoice page. Credit that covers everything the invoice owes settles it, and its order is fulfilled as for any other payment.

### The Credit tab

Every client has a **Credit** tab on their profile. It shows the balance and the credit history, newest first. Each line says why the balance moved, by how much (positive adds, negative takes) and what the balance was left at, and links the invoice it concerned:

- credit added or deducted by staff, with the reason staff gave;
- credit applied to an invoice, by staff, by the client or by the renewal sweep, and credit returned from an invoice when it is removed, cancelled or lowered;
- a refund paid back as credit;
- a paid top-up, and a refund of one;
- a payment that took more than the invoice owed (or could not be recorded on its invoice) and went to the balance;
- a legacy ledger entry that was deleted and its credit move undone.
- a credit note given as account credit, and a credit note voided (see Credit notes below).

The history is the client ledger itself. An entry that holds the money (a payment, a refund, a transaction added to credit) carries the movement. A movement that moved no cash (credit applied to an invoice, a staff adjustment) is a ledger line with no money in or out; those lines stay out of the transaction list, the transaction reports and the data export. Movements from before the history existed are not itemised; the balance is right regardless.

To correct the balance, use **Add credit** or **Deduct credit** on the tab. A reason is required and is kept on the history line (the client does not see it); the client is emailed the change and the new balance. A deduction never takes more than the balance holds (`CLIENT_CREDIT_INSUFFICIENT`). A ledger entry that is part of the history cannot be edited or deleted (`TRANSACTION_CREDIT_LOCKED`): correct it with a new adjustment.

### Adding funds (top-ups)

A client adds funds from **Credit, Add funds** in the client area. They choose an amount between two limits you set in System Settings, in their billing currency:

- `billing.credit.topup_min`: the least one top-up may add (default 5);
- `billing.credit.topup_max`: the most one top-up may add (default 1000);
- `billing.credit.topup_max_open`: the most unpaid top-up invoices one client may hold at once (default 3, from 1 to 20). A further top-up is refused with `CREDIT_TOP_UP_TOO_MANY_OPEN` until one is paid or cancelled.

A top-up is an invoice with one fixed line for the amount and no tax, which the client pays through the ordinary payment page: a bank transfer you confirm, or an installed payment gateway. Its amount is added to the balance in the same step that marks the invoice paid, once, however many times the payment is confirmed or retried. The client is emailed the new balance.

A top-up is not an order: paying it fulfils nothing and renews nothing. Its cash counts as income once, when it is paid; credit later spent on another invoice adds no income of its own. Credit cannot be applied to a top-up invoice (`INVOICE_TOP_UP_NO_CREDIT`), and its line, tax rate and amount cannot be edited or duplicated (`INVOICE_TOP_UP_FIXED`). An unpaid top-up never turns overdue and no reminder is sent for it; you can cancel it. A paid top-up cannot be cancelled.

A paid top-up is refunded by hand only, as a **Manual** refund (`INVOICE_TOP_UP_REFUND_MANUAL_ONLY` for a gateway refund or a refund to credit). The refunded amount is taken off the client's balance in the same step. If the client has already spent the credit and the balance is short, the refund is refused whole (`CLIENT_CREDIT_INSUFFICIENT`) and nothing is recorded; refund what is left, or recover the rest outside the system.

## Refund

Open the **Refund** tab on a paid or partially refunded invoice.

<Steps>
<li>

Select the **transaction** to refund.

</li>
<li>

Enter the **amount** (partial refunds are allowed).

</li>
<li>

Choose a **Refund Type**:
- **Refund through Gateway**: sends the refund back through the original payment gateway.
- **Manual Refund Processed Externally**: records a refund that you have already processed outside the system.
- **Add to Client's Credit Balance**: credits the amount to the client's account.

</li>
<li>

Click **Refund**.

</li>
</Steps>

A partial refund moves the invoice to **Partially Refunded**. A Partially Refunded invoice can be refunded again up to the remaining paid amount. The invoice moves to Refunded once refunds cover everything that was paid.

Only one refund at a time per invoice. If another refund is still waiting on a gateway response, the panel shows `INVOICE_REFUND_CONFLICT`.

If the invoice was never paid through a gateway, "Refund through Gateway" is refused (`INVOICE_NOT_GATEWAY_PAID`). If the gateway declines the refund, the panel shows `GATEWAY_REFUND_REFUSED`.

If credit was applied toward the payment being refunded, a WARNING panel appears after the refund explaining how much credit was involved.

<Callout type="warning">
A refund through the gateway cannot be undone. Confirm the amount carefully before submitting.
</Callout>

Refund limits:
- Cannot refund more than what was paid and not yet refunded (`INVOICE_REFUND_EXCEEDS_PAID`).

An invoice with an item a plugin sells can be refunded only while that plugin can be asked how much may go back. If the plugin is switched off, not configured or waiting for its data migration, the refund is refused (`REFUND_ADVICE_UNAVAILABLE`): enable it first. Once the plugin is uninstalled the refund goes through. When the whole invoice is refunded before the plugin was told it was paid, nothing is delivered and nothing is taken back.

## Credit notes

A credit note reverses part or all of an invoice that was already paid. It is a numbered document the client receives, and it is **not the same as invoice credit**: invoice credit is balance a client spends on an invoice (the Credit tab above), a credit note is issued against a paid invoice and gives value back.

<Callout type="warning">
The numbering is a cautious default and has not been checked against any law. Credit notes are numbered `CN-0001`, `CN-0002` and so on from their own counter, and the PDF carries the seller details you set in System Settings. Before you rely on them, check with an accountant or your local authority what your jurisdiction requires of the numbering, the content, the retention and the delivery of such a document. The panel does not connect to any tax authority.
</Callout>

### Issue a credit note

Open the **Credit notes** tab of a paid or partially refunded invoice and click **Issue credit note**.

<Steps>
<li>

Enter the **lines** credited: a description, a price before tax and a quantity. **Use the invoice lines** copies the invoice's own lines, which credits the whole invoice.

</li>
<li>

Choose where the value goes:
- **Account credit** puts the total on the client's credit balance. It shows in the credit history as a credit note, and the client can spend it on invoices.
- **Gateway refund** pays the total back through the gateway that took the money. It is one refund of the invoice, made by the same operation as **Refund**, so the money moves once and the refund is listed once in the invoice, the ledger and the reports.

</li>
<li>

Enter the **reason**. It is printed on the note, so the client reads it.

</li>
<li>

Click **Issue**. The note gets its number, the value goes back, and the client is emailed the note.

</li>
</Steps>

The tax on the note follows the invoice at the invoice's own rate. The sub total, the tax and the total are shown as you type.

How much can be credited: the invoice's charge before credit (sub total plus tax) less every refund and every earlier credit note given as account credit. A note above that is refused (`CREDIT_NOTE_EXCEEDS_CREDITABLE`); the same limit holds when two staff members issue notes for one invoice at the same moment, and the second is refused or waits for the first. A gateway refund note is also held to the money the gateway took and can still return (`INVOICE_REFUND_EXCEEDS_PAID`), and the refund is refused as it is anywhere else when the gateway declines it (`GATEWAY_REFUND_REFUSED`); no note is created then.

A credit note given as account credit also lowers what the invoice can still be refunded in cash, so the same money cannot go back twice. A refund made on its own, with **Refund**, does not create a credit note; issue a gateway refund note instead when you need the document.

A credit note given as account credit cannot be issued while a gateway refund of the same invoice is still waiting for its gateway (`INVOICE_REFUND_CONFLICT`); the amount that refund will take is already counted as not creditable. Issue the note once the refund is recorded or its claim has run out. In the other order, a credit note already issued is taken out of what a later refund may return.

An invoice with an item a plugin sells takes no account credit note (`CREDIT_NOTE_OFFER_REFUND_ONLY`), because the plugin is told of refunds only. Refund it from the **Refund** tab, or, when it was paid through a gateway, issue a gateway refund note. The note is refused (`REFUND_ABOVE_PLUGIN_LIMIT`) when the plugin allows less than its amount.

Some gateways accept a refund and pay it out later, for example when the client has to claim it. The note is then issued at once with the status **Issued** and the reference of that refund. The panel follows the refund: when it is paid out the note becomes **Applied** and the client is emailed, and when it ends without a payout the note is voided and its amount can be refunded or credited again.

A credit top-up invoice takes no credit note (`CREDIT_NOTE_TOP_UP_INVOICE`): it is credit already, and a paid top-up is refunded by hand. An invoice that is not paid takes none either (`INVOICE_NOT_PAID`).

### Numbers, gaps and retention

A number is taken as the last step before the note is saved, once every check has passed, and a save that fails is retried under the same number. The counter is a database sequence, which hands a value out for good, so it **cannot promise there are no gaps**: a server that stops between taking a number and saving the note, or a note that is refused only after the invoice changed under it, leaves its number unused. If your jurisdiction requires gap-free numbering, check that against how you operate before relying on it.

An issued credit note is never deleted. It can only be voided, and a voided note keeps its number and stays in the list and in the client's list, shown with a grey **Voided** label on its PDF.

### List, open, void and PDF

**Billing, Credit Notes** lists every note, newest first. The search box looks at the number, the reason, the refund reference and the id (a whole number matches the id), and **Filters** narrows by client, status and method. The search, the filters and the page stay in the address, and the server applies them before it pages. Open a note to see its lines, its totals, the refund reference of a gateway refund note and, for a voided one, why it was voided.

- **Void credit note** asks for a reason. For a note given as account credit, the value comes off the client's balance and off the invoice's credited amount, so the invoice can be credited or refunded again. If the client has already spent the credit and the balance is short, the void is refused whole (`CLIENT_CREDIT_INSUFFICIENT`).
- A gateway refund note cannot be voided by hand (`CREDIT_NOTE_REFUND_NOT_VOIDABLE`), paid out or still waiting for the gateway: the refund cannot be taken back.
- **Download PDF** prints the note in the client's language (English, Russian, Armenian, German or Spanish), with the seller from System Settings. A note over the line limit (`InvoicePdf__MaxLines`) cannot be rendered (`INVOICE_PDF_EXCEEDS_LIMIT`).

### Reports

Credit notes add no income of their own. A note given as account credit leaves the income as the payment made it (the cash stays taken; the credit is a balance, and credit spent later on another invoice adds no income). A gateway refund note counts its refund once, as the refund. The credit-only history line a note writes stays out of the transaction list and the transaction reports like every other balance movement.

## Tax rules

A tax rule sets the tax rate that new invoices are raised at. Each rule has a **Name**, a **Country**, an optional **Region**, a **Tax type**, an **Applies to** audience, a **Rate (%)** and an **Enabled** switch. There is at most one rule per country, region and audience (`TAX_RULE_ALREADY_EXISTS`). A rule without a region covers the whole country; a rule with a region covers clients whose state matches it. The **Default rule** country (no country, no region) is the rate used for a client no other rule matches. The **Tax type** (VAT, GST, Sales tax or Other) is a label for people and reports; it does not change the calculation. **Applies to** says who the rule is for: all clients, individuals (clients with no Tax ID) or businesses (clients with a Tax ID).

### How the rate is picked

When a new invoice is raised for a client, the panel picks one rate for it:

1. If **billing.tax.enabled** is off in System Settings, the invoice is not taxed. The setting is on by default and switches automatic tax off for everyone.
2. If the client is **Tax Exempt**, the invoice is never taxed.
3. If the client is a business with a valid VAT number in an EU country other than the seller's country, or in the United Kingdom, the invoice is raised under the reverse charge: no tax is added (see [VAT numbers and the reverse charge](#vat-numbers-and-the-reverse-charge)).
4. Otherwise the panel looks for an enabled rule for the client's country and region first, then for an enabled rule for the whole country, and last for the enabled default rule. At each of the three places a rule written for the client's own kind (individuals or businesses) wins over a rule written for all clients. The rate of the first one found is used. A client with no country can only be taxed by the default rule.
5. If there is no such rule, the invoice is not taxed.

This applies to order invoices, renewal invoices, invoices for billable items, invoices converted from a quote and invoices created by staff. Credit top-up invoices are never taxed.

Each invoice line shows the tax rate and the amount of tax that falls on it; the line amounts add up to the invoice's tax exactly. One rate still applies to the whole invoice.

The rate is fixed on the invoice when it is raised. Changing or deleting a rule later, or changing the client, does not change an invoice that was already issued.

### VAT numbers and the reverse charge

A business that is registered for VAT in another EU country, or in the United Kingdom, is not charged VAT by a seller abroad. It accounts for the VAT itself. The panel does this on its own for a client whose VAT number it has checked.

**The client's number.** The client's **Tax ID** is its VAT number. Staff enter it on the client's Profile, and the client can enter it in the portal on the Account Details tab. It may be typed with or without its country prefix, with spaces or dots (`DE 123.456.789`, `DE123456789` and `123456789` are the same number). The country it is checked for is the client's billing country.

**The check.** The number is checked against the European Commission's VIES service for an EU member state (Greece is checked as `EL`) and against the UK tax authority's VAT number lookup for a United Kingdom number. The service answers one of three things:

- **Valid.** The client page shows the status, the date of the check and the registered name and address the service returned, when it returns them.
- **Not valid.** The number is not registered.
- **No answer.** The service, or the member state behind it, could not be reached. This is never stored as not valid: the client keeps the status it had and the date of the check that gave it, and the check is tried again later. The **Check again** button shows the refusal `VAT_SERVICE_UNAVAILABLE`.

The check runs by itself in the background when the number or the billing country is saved, by staff or by the client, so the person saving never waits for the service. Staff can run it again at any time from the **VAT number** card on the client's Summary. A change of the number or of the country clears the earlier status until the new number is checked. A number cannot be checked while the client has no number (`CLIENT_VAT_NUMBER_MISSING`) or a billing country with no register, that is any country other than the EU member states and the United Kingdom (`CLIENT_VAT_COUNTRY_NOT_SUPPORTED`). A United Kingdom number cannot be checked until the operator has set the UK tax authority credentials (`HMRC_VAT_CLIENT_ID` and `HMRC_VAT_CLIENT_SECRET`): the **Check again** button then shows the refusal `VAT_CHECK_NOT_CONFIGURED`, which no waiting will cure, and the daily re-check leaves United Kingdom clients out.

**The daily re-check.** Every day at 02:00 UTC the panel checks again the numbers that were never judged and the numbers whose last check is more than 7 days old, up to 500 clients a day, oldest first. A number that has stopped being valid is therefore found, and the reverse charge stops for new invoices. If the register of one country gives no answer several times in a row, the run stops asking about that country and carries on with the others, and tries that country again the next day. Operators can change the hour, the age, the size of a run, or switch the re-check off for a server with no outbound internet, in the `ScheduledJobs` settings (`RecheckVatNumbersHour`, `VatRecheckAfterDays`, `VatRecheckBatchSize`, `VatRecheckStopAfterUnavailable`, `VatCheckValidForDays`, `DisableVatRechecks`). A UK client's verdict is only refreshed when the UK tax authority credentials (`HMRC_VAT_CLIENT_ID`, `HMRC_VAT_CLIENT_SECRET`) are set; without them the re-check leaves UK clients out, and their valid check stops keeping the reverse charge once it is older than `VatCheckValidForDays`. A run checks at most `VatRecheckBatchSize` clients, so a large client base may need a bigger value: about `VatRecheckBatchSize` x (`VatCheckValidForDays` - `VatRecheckAfterDays`) clients fit in one validity window. `VatCheckValidForDays` must be greater than `VatRecheckAfterDays`, or the panel refuses to start.

**When the reverse charge applies.** A new invoice is raised under the reverse charge when all of these hold: automatic tax is on, the client is not **Tax Exempt**, the client's last completed check of its VAT number is **Valid** and no older than 30 days (`VatCheckValidForDays`, so a number that went invalid while the re-check was not running cannot keep the reverse charge for ever), the client's billing country is an EU member state or the United Kingdom, and it is not the seller's country. A client in the seller's own country is taxed as usual, and so is a client in any other country, a client with no number, and a client whose number is not valid or was never judged. The invoice then carries no tax. Its detail page, the portal and the PDF say that the reverse charge applies and show the client's VAT number. The manual **Tax Exempt** switch keeps working as the override: such a client is never taxed, and the invoice states no reverse charge. The rate cannot be typed by hand for a client invoiced under the reverse charge (`CLIENT_REVERSE_CHARGE_APPLIES`); the invoice keeps what it was raised with, and a number that stops being valid changes only invoices raised afterwards.

**The seller's country and VAT number.** Set the seller's country in System Settings, **billing.tax.seller_country**, as a two-letter code such as `DE`. It is empty by default, and while it is empty the reverse charge never applies. The seller's own tax number is the existing setting **portal.legal.tax_id**, which the invoice PDF prints.

**The UK check.** The UK tax authority asks for the credentials of an application you register on its developer hub. Set `HMRC_VAT_CLIENT_ID` and `HMRC_VAT_CLIENT_SECRET` (see [Configuration](../operators/configuration.md)). Without them a UK number is never judged: its client stays taxed. EU numbers need nothing.

### Add, edit and delete a rule

Go to **Settings → Tax Rules** to see the rules, a country's whole-country rule first and then its regions. Type part of a name, a country code or a region in the search box to find a rule. The **Filters** button narrows the list to the rules that are enabled or switched off; an applied filter shows as a chip you can remove. The list is paged, 20 rules to a page, and the search, the filter and the page stay in the address. Search treats `%` and `_` as ordinary characters.

<Steps>
<li>

Click **Add Tax Rule**.

</li>
<li>

Enter a **Name**, for example "Germany VAT", and choose the **Country**.

</li>
<li>

Enter a **Region** only if the rule is for one state of the country. Leave it empty for a rule that covers the whole country.

</li>
<li>

Choose the **Tax type** and who the rule **Applies to**. To make the rule a default rule, choose **Default rule** as the Country; a default rule has no region.

</li>
<li>

Enter the **Rate (%)**, from 0 to 100 with up to three decimals; any other value is refused with `TAX_RULE_RATE_INVALID`. Keep **Enabled** on, because only enabled rules are used on new invoices.

</li>
<li>

Click **Add**. A refusal, such as a second rule for the same country and region, is shown inside the dialog.

</li>
</Steps>

To change a rule, use its edit action in the list, change the fields and click **Save**. To remove one, use its delete action and confirm **Delete**. To stop using a rule without losing it, edit it and turn **Enabled** off.

<Callout type="note">
Deleting a rule does not change invoices already issued. They keep the rate they were taxed at.
</Callout>

### VAT rates and digital services {#vat-rates-and-digital-services}

A consumer in an EU member state other than yours is taxed on electronic services at the VAT rate of their own country, not at yours. The panel keeps the rates for this and picks one on the invoice when a new invoice is raised.

Go to **Settings → VAT Rates** to see the rates, ordered by country and then by the day each applies from. Each row has a **Member state**, a **Kind** (standard or reduced), a **Rate (%)** and a **Valid from** date. A rate stays in force until a later row of the same country and kind starts, so an invoice keeps the rate that applied on its invoice date. To change a rate, add a row with the new start day instead of editing the old one; edit a row only to correct a mistake. There is at most one row per country, kind and start day (`VAT_RATE_ALREADY_EXISTS`), the country must be an EU member state, and the rate is from 0 to 100 with up to three decimals (`VAT_RATE_INVALID`). Deleting a row does not change invoices already issued.

The standard rates of the 27 member states ship with the application and are imported when it starts. A shipped rate is added only when the country holds no standard row that starts on the same day or later, and a row that is there is never changed. So a rate you edited survives every restart, a row whose start day you moved later is not brought back beside it (that would leave two rates in force), and a new release brings a changed rate as a new row. A shipped row you delete comes back at the next start unless the country holds a newer row. A reduced rate depends on what is sold, so none ships. A reduced rate you enter is stored for reference only: the panel never applies it to an invoice on its own, and only the standard rate is used.

<Callout type="note">
The panel does not track the EU threshold of 10,000 euro a year for cross-border sales to consumers. Below it a seller may charge the VAT of their own country, so while you are below it leave **billing.tax.seller_country** empty and let the tax rules decide. Once you pass it, set the setting.
</Callout>

The destination rate is used when all of these hold:

1. **billing.tax.seller_country** in System Settings holds your country as a two-letter code, for example `DE`. It is empty by default, which turns destination rates and the reverse charge off, and the tax rules alone decide the rate.
2. The client's country is a different country, and the client has no **Tax ID**. A client with a Tax ID is a business and never gets a destination rate: if its VAT number is valid in another EU country or in the United Kingdom it is invoiced under the reverse charge (see [VAT numbers and the reverse charge](#vat-numbers-and-the-reverse-charge)), otherwise it keeps the rate of the tax rules.
3. Every line of the invoice is a **digital service**. Tick **Digital service** on a product that counts as an electronic service for VAT (hosting, a licence, a domain that counts as one). It is a different switch from the product type Digital, which says how the product is delivered. An invoice with any other line, such as a manual line, keeps the rate of the tax rules, because one invoice carries one rate.
4. The VAT rates hold a standard rate for the client's country that started on or before the invoice date.

A client in your own country keeps the rate of the tax rules. The rate is fixed on the invoice when it is raised, as for any other rate.

### The OSS report {#the-oss-report}

**Reports → OSS (One Stop Shop)** lists, for a quarter, the value invoiced and the VAT collected per EU member state, VAT rate and invoice currency, which is the data of the quarterly One Stop Shop VAT return. A rate that changed inside the quarter gives the country one row per rate, because each invoice is reported at the rate it was issued with. A refund and an account credit note are taken off the quarter they were made or issued in. The API route is `GET /api/reports/oss`.

### Prices that include tax

Turn on **billing.tax.prices_include_tax** in System Settings when the prices you list already include tax. A new invoice for a client who is taxed at a rate above zero then charges the listed prices: the panel takes the tax out of the lines to get the amount before tax, rounds each line to the currency's smallest unit and shows the amount before tax and the tax separately. The lines' prices are never rounded one by one, so the difference does not grow with the quantity: 1000 units at 1.00 with 20% tax come to a total of 1000.00. Where no amount before tax adds back to the listed total exactly, the total can differ from it by one smallest unit of the currency. A client who owes no tax (tax exempt, reverse charge or no rule) pays the listed prices as they are. The setting is off by default, and tax is then added on top of the prices.

### What is not covered yet

- Different tax rates on the lines of one invoice. Each line shows its tax, but one rate applies to the whole invoice.
- VAT numbers outside the EU and the United Kingdom (for example Norway or Switzerland) are not checked, and the reverse charge does not apply to them.
- Northern Ireland numbers with the `XI` prefix.

## Cancel and delete

- **Mark Cancelled**: cancels an unpaid invoice. Cannot cancel a paid, refunded, or already-cancelled invoice (`INVOICE_CANCEL_NOT_ALLOWED`). Cannot cancel an invoice that has a payment; refund or delete the payment first (`INVOICE_HAS_PAYMENTS`).
- **Delete**: permanently removes the invoice. Only Draft or Cancelled invoices can be deleted (`INVOICE_NOT_DELETABLE`).

## PDF

Click **Download PDF** or **Print** on the invoice page to generate a PDF.

- The PDF prints in the client's language (English, Russian, Armenian, German or Spanish), with a small coloured status label beside the title: green for paid, red for overdue, amber for unpaid or payment pending, grey for draft, cancelled or refunded. Draft invoices are only accessible by staff.
- An unpaid invoice shows what is due and when, a **Pay online** link to the invoice page in the client portal and, when bank transfer is enabled and filled in, the bank details with the invoice reference.
- The seller block is read from System Settings: the company name (**portal.legal.company_name**, the site name when empty) and the address (**portal.contact.address**), both in the client's language when that language variant is set, the tax ID (**portal.legal.tax_id**), the registration number (**portal.legal.registration_number**), the e-mail (**portal.contact.email**) and the phone (**portal.contact.phone**). The accent colour is **portal.brand.primary**.
- Invoices with more than 500 lines cannot be downloaded as a PDF (`INVOICE_PDF_EXCEEDS_LIMIT`). The limit is set by `InvoicePdf__MaxLines` in the configuration.

<Callout type="note">
The Pdf Batch screen is not available yet and is not documented here.
</Callout>

## Fulfilment

The **Fulfilment** tab on an invoice shows the fulfilment status of any digital product lines, whether the fulfilment plugin has delivered the product, is retrying, or has failed.

## Gateway payments

When a client pays online, the payment appears automatically on the invoice once the gateway confirms it. To see the raw gateway events, go to **Billing → Gateway Log**.

For details on configuring payment gateways, see [Payment gateways and plugins](/payments/gateways).

### Paying through a gateway in another currency {#gateway-currency-conversion}

A gateway that cannot charge the invoice currency is normally not offered for that invoice. On **Currencies, Currency conversion at payment** you can allow chosen gateways to charge another enabled currency instead (`billing.gateway.currency_conversion_modules`). The client then sees the gateway with the converted amount, and when they start the payment:

- the invoice amount is converted at the panel's exchange rate of that moment and rounded up to the charge currency's smallest unit, so the money taken always covers the invoice;
- that rate is locked with the payment session, and the payment is recorded on the invoice in the invoice currency at the locked rate, however the rates change before the gateway confirms it;
- a payment below the quoted amount, or in a currency other than the quoted one, never marks the invoice paid.

A conversion needs fresh rates. When the invoice currency's or the charge currency's rate was last updated longer ago than **Oldest exchange rate (hours)** (`billing.gateway.currency_conversion_max_rate_age_hours`, 1 to 720, 48 by default), or never, the conversion is refused and the gateway is not offered for that invoice. The base currency and a rate you set by hand (pinned) never count as stale.

Automatic charges of a saved card or other stored method are never converted: a stored method whose gateway cannot charge the invoice currency is refused (`GATEWAY_CURRENCY_MISMATCH`), and the client pays through the invoice's pay link instead, where a converting gateway is offered.
