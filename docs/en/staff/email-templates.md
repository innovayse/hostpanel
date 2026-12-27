---
title: Email templates
description: "Edit Hostpanel transactional email templates per language (English, Russian, Armenian, German, Spanish), use placeholders and check mail delivery."
keywords: "email templates, placeholders, transactional email, mail delivery"
---

# Email templates <Label type="admin" />

<DemoLink path="/settings/email-templates" />

## How templates work

Each email template has a **slug** that identifies it in the code. One version is stored per language (English, Russian, Armenian, German and Spanish). Some templates are created at start-up; others are created on first use. If a version does not exist for the client's language, the email is sent in English.

Creating a version for a slug and language that already exists returns `EMAIL_TEMPLATE_ALREADY_EXISTS`. A template that does not exist returns `EMAIL_TEMPLATE_NOT_FOUND`.

<Callout type="tip">
Templates you have edited are never overwritten on upgrade. Your changes are safe.
</Callout>

## The Email Templates screen

Go to **Settings → Email Templates**. Subtitle: "Email Templates."

**Columns:** Name, Subject, Languages, Edit.

## Edit a template

<Steps>
<li>

Find the template row and click **Edit**.

</li>
<li>

Select the language tab you want to edit. A tab marked as missing has no stored version; saving it creates one.

</li>
<li>

Edit the **Subject**, **Description** and **Body (HTML)**.

</li>
<li>

Click **Save**.

</li>
</Steps>

## Placeholders

Placeholders use the Liquid template language. A variable is written as <code v-pre>{{ name }}</code> or <code v-pre>{{ object.field }}</code>, with names in lowercase and underscores. Every template has access to the brand and site variables:

```liquid
{{ brand.primary }}: primary brand colour
{{ brand.primary_dark }}: dark variant of the primary colour
{{ brand.on_primary }}: text colour on the primary background
{{ brand.accent }}: accent colour
{{ brand.logo_url }}: URL of the brand logo
{{ site.name }}: the name of the site
```

Example using a condition and a loop:

```liquid
{% if invoice.total > 0 %}
  <p>Invoice #{{ invoice.id }} for {{ invoice.total }} {{ invoice.currency }}</p>
{% endif %}

{% for item in items %}
  <li>{{ item.name }}</li>
{% endfor %}
```

## Templates and their placeholders

### Account

<SettingTable :settings="[
  { name: 'welcome', type: 'string', default: '', description: 'Sent to a new client after account creation. Placeholders: client.email' },
  { name: 'user-invite', type: 'string', default: '', description: 'Sent when a user is invited to a client account. Placeholders: invite_link, client_name, first_name' },
  { name: 'user-email-verification', type: 'string', default: '', description: 'Local accounts only. Sent to verify a new email address. Placeholders: verification_link' },
  { name: 'user-password-reset', type: 'string', default: '', description: 'Local accounts only. Sent when a password reset is requested. Placeholders: reset_link' },
  { name: 'user-email-change', type: 'string', default: '', description: 'Local accounts only. Sent to confirm an email address change. Placeholders: confirmation_link' },
  { name: 'user-email-changed-notice', type: 'string', default: '', description: 'Local accounts only. Sent to the old address after an email address is changed. Placeholders: new_email' },
]" />

### Billing

<SettingTable :settings="[
  { name: 'invoice-created', type: 'string', default: '', description: 'Sent to the client when an invoice is created. Placeholders: invoice.id, invoice.total, invoice.currency' },
  { name: 'payment-received', type: 'string', default: '', description: 'Sent to the client when a payment is recorded. Placeholders: invoice.id, invoice.total, invoice.transaction_id' },
  { name: 'invoice-renewal-reminder', type: 'string', default: '', description: 'Sent when a renewal reminder is due. Placeholders: invoice.id, invoice.total, invoice.currency, invoice.due_date, invoice.url' },
  { name: 'gateway-payment-stalled-admin', type: 'string', default: '', description: 'Sent to staff when a gateway payment has been pending too long. Placeholders: invoice.id, client.id, module, pending_hours' },
  { name: 'gateway-payment-credited-admin', type: 'string', default: '', description: 'Sent to staff when a gateway payment took money the invoice could not record and the amount was added to the client credit balance or held for manual resolution. Placeholders: invoice.id, client.id, module, reference, amount, currency, credited' },
  { name: 'gateway-payment-without-reference-admin', type: 'string', default: '', description: 'Sent to staff when a gateway reports a payment as paid but sends no payment reference. Nothing is recorded; the operator must find and record it by hand. Placeholders: invoice.id, client.id, module, amount, currency' },
  { name: 'gateway-payment-reversed-admin', type: 'string', default: '', description: 'Sent to staff when a gateway reports the payment an invoice was settled through as no longer paid (refunded, reversed or charged back at the gateway). The invoice and the ledger are not changed; the operator checks the payment at the gateway. Placeholders: invoice.id, client.id, module' },
  { name: 'gateway-reversal-surplus-shortfall-admin', type: 'string', default: '', description: 'Sent to staff once when a gateway reverses a payment that had taken more than its invoice owed and the client credit balance no longer holds all of the part beyond the invoice; what it held was taken back and the rest is for the operator to settle with the client. Placeholders: invoice.id, client.id, module, currency, taken_from_credit, shortfall' },
]" />

### Services

<SettingTable :settings="[
  { name: 'service-provisioned', type: 'string', default: '', description: 'Sent to the client when a service is provisioned. Placeholders: service.id, service.provisioning_ref, service.product_name, service.domain, service.username, service.url, service.panel_url, service.server_ip, service.nameservers' },
  { name: 'service-termination-failed-admin', type: 'string', default: '', description: 'Sent to staff when service termination fails. Placeholders: service.id, reason' },
  { name: 'trial-ending', type: 'string', default: '', description: 'Sent to the client before a free trial ends, on each reminder day of the product. Placeholders: trial.service_id, trial.product_name, trial.end_date, trial.service_url, days_left' },
  { name: 'trial-converted', type: 'string', default: '', description: 'Sent to the client when a free trial is converted and its invoice is raised. Placeholders: trial.service_id, trial.product_name, trial.end_date, trial.service_url, payment_due_date' },
  { name: 'trial-ended', type: 'string', default: '', description: 'Sent to the client when a free trial is terminated. Placeholders: trial.service_id, trial.product_name, trial.end_date, trial.service_url' },
]" />

The three trial templates (`trial-ending`, `trial-converted`, `trial-ended`) are created in English, Russian, Armenian, German and Spanish, like the other templates. There is no French version, so a client whose language is French gets the English text.

### Plugins

<SettingTable :settings="[
  { name: 'plugin-change-ended-admin', type: 'string', default: '', description: 'Sent to staff when a plugin change the panel applied in the background has ended: the new version is loaded and running, or it could not be loaded and the previous version was restored or the plugin was left uninstalled. Placeholders: plugin_id, from_version, to_version, applied, error, restored_version' },
  { name: 'pending-gateway-refund-attention-admin', type: 'string', default: '', description: 'Sent to staff when a gateway paid out a refund the invoice could not record; the amount stays reserved until staff resolve it. Placeholders: invoice.id, module, amount, reason' },
  { name: 'pending-gateway-refund-overdue-admin', type: 'string', default: '', description: 'Sent to staff once per refund when a gateway refund is still waiting for its payout after ScheduledJobs.PendingRefundAlertAfterHours (default 72). Placeholders: invoice.id, module, amount, pending_hours' },
]" />

### Support tickets

<SettingTable :settings="[
  { name: 'ticket-created', type: 'string', default: '', description: 'Sent to the department when a ticket is opened. Placeholders: ticket.id, ticket.subject' },
  { name: 'ticket-replied', type: 'string', default: '', description: 'Sent to the client (staff reply) or department (client reply). Placeholders: ticket.id, ticket.subject' },
  { name: 'ticket-closed', type: 'string', default: '', description: 'Sent to the client when a ticket is closed. Placeholders: ticket.id, ticket.subject' },
]" />

### Domains

<SettingTable :settings="[
  { name: 'domain-registered', type: 'string', default: '', description: 'Sent to the client when a domain is registered. Placeholders: domain.id, domain.name, domain.registrar, domain.expires_at' },
  { name: 'domain-transferred', type: 'string', default: '', description: 'Sent to the client when a domain transfer completes. Placeholders: domain.id, domain.name, domain.registrar, domain.expires_at' },
  { name: 'domain-renewed', type: 'string', default: '', description: 'Sent to the client when a domain is renewed. Placeholders: domain.id, domain.name, domain.new_expires_at' },
  { name: 'domain-expiring', type: 'string', default: '', description: 'Sent as a domain approaches its expiry date. Placeholders: domain.id, domain.name, domain.expires_at, domain.days_until_expiry' },
  { name: 'domain-expired', type: 'string', default: '', description: 'Sent when a domain passes its expiry date. Placeholders: domain.id, domain.name, domain.linked_service_id' },
  { name: 'domain-registration-failed', type: 'string', default: '', description: 'Sent to the client when domain registration fails. Placeholders: domain.name, invoice.id' },
  { name: 'domain-registration-failed-admin', type: 'string', default: '', description: 'Sent to staff when domain registration fails. Placeholders: domain.name, client.id, invoice.id, reason' },
  { name: 'domain-renewal-failed-admin', type: 'string', default: '', description: 'Sent to staff when domain renewal fails. Placeholders: domain.name, client.id, invoice.id, reason' },
]" />

## Mail delivery

Templates are sent through the SMTP settings configured in the [Configuration reference](/operators/configuration).

Clients can see the emails sent to them in the **Emails** section of the client portal.
