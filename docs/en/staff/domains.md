---
title: Domains
description: "Run domains in Hostpanel: statuses, registration, transfer in, renewal, expiry warnings and what happens when the registrar refuses."
keywords: "domains, domain registration, domain transfer, domain renewal, registrar"
---

# Domains <Label type="admin" />

## Domain statuses

| Status | What it means |
|--------|---------------|
| Pending Registration | Registration requested; waiting for the registrar to confirm |
| Pending Transfer | Transfer initiated; waiting for the registrar to complete it |
| Active | Registered and resolving normally |
| Expired | Registration period ended; domain is no longer resolving |
| Redemption | In the registrar's redemption grace period; recoverable with a fee |
| Transferred | Transferred out to another registrar |
| Cancelled | Registration was cancelled before it became Active |

Customers see Pending Registration, Active, Expired and Cancelled in their client portal. See [Client portal guide](/customers/portal) for the customer view.

## Which registrar answers

Every domain operation goes to the registrar plugin its TLD names in TLD pricing, and a domain keeps going to the registrar it was
placed at even after its TLD is pointed at another one. A registrar is a plugin: install it and switch it on in Integrations, and its
connection settings are saved there. When the plugin is missing, switched off or lacks a required setting, or the TLD names no
registrar, the operation answers that no registrar is configured and nothing is changed. A registrar that does not offer DNS
management, email forwarding or a WHOIS lookup simply does not show those actions on the domain.

## Domain registration

When a client orders and pays for a domain:

1. Hostpanel sends a registration request to the registrar.
2. The domain moves to **Pending Registration**.
3. Most registrars confirm immediately and the domain becomes **Active**. Some confirm later; a background job checks all pending domains every **15 minutes** and activates them once the registrar confirms.

When registration succeeds, the customer receives `domain-registered`. If registration fails, the customer receives `domain-registration-failed`, staff receive `domain-registration-failed-admin`, and the order line is refunded automatically. The domain record stays Cancelled.

## Domain transfer in

When a client transfers a domain in:

1. The client provides the domain name and its authorization code (EPP code) during the order.
2. The domain moves to **Pending Transfer**.
3. When the registrar confirms the transfer, the domain moves to **Active** and the customer receives `domain-transferred`.

There is no cancel transfer button in the admin interface. Contact the registrar directly to cancel a pending transfer if needed.

## The domain page

Open a client, go to their **Domains** tab and click a domain to open its detail page.

**Cards on the page:**

| Card | Contents |
|------|---------|
| Domain Info | Order, order type, domain name, registrar, first payment amount, recurring amount |
| Nameservers | Nameserver 1-5; saved to the registrar on change (`NAMESERVERS_UPSTREAM_FAILED` if the registrar refuses) |
| Registrar Commands | Register, Renew, Modify Contact Details, Get EPP Code, Enable / Disable ID Protection, Turn auto renew on / off at the registrar |
| Domain contacts | Administrative, technical and financial contacts the client saved, read-only |
| Dates & Billing | Registration period, expiry date, renewal price, subscription ID |
| Management Tools | DNS Management, Email Forwarding, ID Protection, Renew from the panel, Registrar Lock |
| Admin Notes | Staff-only notes |
| DNS Records | DNS record table (add, edit, delete; `DNS_RECORD_UPSTREAM_FAILED` if the registrar refuses) |
| Email Forwarding | Forwarding rule table |
| Domain Reminder History | Table of reminder emails sent for this domain |

**Management Tools toggles:**
- **DNS Management**: enables the DNS record table.
- **Email Forwarding**: enables the email forwarding table.
- **ID Protection** / **WHOIS Privacy**: hides registrant contact details in WHOIS (`WHOIS_PRIVACY_UPSTREAM_FAILED` if refused; `REGISTRAR_WHOIS_PRIVACY_UNAVAILABLE` if the registrar does not support it).
- **Renew from the panel**: controls whether a renewal invoice is raised automatically before expiry. It never changes anything at the registrar.
- **Registrar Lock**: prevents unauthorised transfers out (`REGISTRAR_LOCK_UPSTREAM_FAILED` if the registrar refuses).

The registrar's own auto renew is a separate setting, changed with **Turn on auto renew at the registrar** and **Turn off auto renew at the registrar** on the Registrar tab (`DOMAIN_AUTO_RENEW_UPSTREAM_FAILED` if the registrar refuses). Turn it off at the registrar for a domain the panel renews, so the registrar does not renew it a second time. These two actions do not change the **Renew from the panel** switch. Registering a domain sets only the panel renewal; auto renew at the registrar stays off unless the operator asks for it.

A domain that has no registrar reference returns `DOMAIN_NO_REGISTRAR_REF` when a registrar command is attempted. Cancelling a domain that cannot be cancelled returns `DOMAIN_CANCEL_NOT_ALLOWED`.

### Contacts saved by the client {#role-contacts}

On the domain page, the **Registrar** tab has a **Domain contacts** card with the **Administrative contact**, **Technical contact** and **Financial contact** the client saved, read-only. A contact that was never saved shows **Not provided**. Each contact also shows whether it may be sent to the registry, with the date the client stated it, and whether it may be published in WHOIS. The client can name the contacts in checkout too; they are then stored here with the new domain. Contacts that may be sent go to the registrar with the registration or transfer and with every change of the registrant; whether the registrar keeps them depends on its plugin. The registrant details still come from the registrar.

## All domains

- **Domains**: shows all domain records across all clients. Use the search box to find a domain by name, and the Filters button to narrow the list by status (for example pending registrations or transfers) and by registrar. The search, the filters and the page stay in the address, so a link or a reload opens the same list. The registrar filter uses the registrar module, so older domains with no module set do not show when a registrar is chosen.

## Import from registrar

A domain that was registered before Hostpanel was set up can be brought into a client without ordering it again. On the **Domains** list click **Import from registrar**:

1. Choose the registrar. Only installed registrar plugins that can list the domains of their account are offered.
2. Choose the client who will own the domains. Every import button stays off until a client is chosen.
3. Find the domain in the table, which shows the domains the registrar holds one page at a time (use **Next** and **Previous**), and click **Import**. A domain already in the panel, whoever owns it, is marked **In the panel** and cannot be imported again. A domain the registrar gives no expiry for is marked **No expiry reported** and cannot be imported.

**What an import does:**
- It adds the domain to the client with the registrar's own reference and the expiry date the registrar reports.
- The status follows the expiry: **Expired** when the expiry has already passed, **Active** otherwise.
- The next due date follows the expiry, and the registration date is the day of the import, because the registrar does not report when the domain was first registered.
- The recurring amount is the renew price of the extension for one year, converted to the client's billing currency. It is zero when the extension is not configured in TLD pricing, has no one year renew price or has no exchange rate, and can be edited on the domain.
- **Renew from the panel** is off. Switch it on on the domain when the panel should raise renewal invoices for it.
- It writes one line, `Imported Domain From Registrar`, to the client's activity log.

**What an import does not do:** it creates no order, no invoice and no charge, sends no email to the client, and changes nothing at the registrar. It reads only the domain's name, reference and expiry from the registrar, so nameservers and contacts are not copied.

The import answers `REGISTRAR_DOMAIN_NOT_FOUND` when the registrar's list does not hold the name, `DOMAIN_IMPORT_EXPIRY_UNKNOWN` when it gives no expiry, `DOMAIN_ALREADY_REGISTERED` when the panel already has the name and `REGISTRAR_OPERATION_UNSUPPORTED` when the registrar offers no domain list.

## Domain renewal

A renewal invoice is raised automatically by a daily job (runs at **05:00 UTC** by default). Renewal reminder emails are sent by another daily job (runs at **06:00 UTC** by default) on the days configured in `billing.renewal.reminder_days`.
- The domain must be Active.
- Renew from the panel must be enabled on the domain.
- The invoice is raised `billing.renewal.invoice_days_before` days before the expiry date.

After payment, Hostpanel sends a renewal request to the registrar. If the registrar accepts, the expiry date is extended and the customer receives `domain-renewed`. If the registrar refuses, staff receive `domain-renewal-failed-admin`.

**Manual renewal:** On the domain page, click **Renew** in the Registrar Commands card, enter the number of years and confirm. The panel shows `RENEWAL_INVOICE_OPEN` if there is already an open renewal invoice for this domain, pay or cancel that invoice first.

Attempting to renew a domain that cannot be renewed (wrong status) returns `DOMAIN_RENEW_NOT_ALLOWED`.

## Expiry warnings

A daily job runs at **09:00 UTC** by default to check domain expiries. For each domain approaching expiry it:

1. Sends one reminder email per threshold: **30**, **14**, **7** and **1 day** before expiry (these thresholds are fixed and not configurable with `billing.renewal.reminder_days`; that setting is for service renewal reminders).
2. Marks domains past their expiry date as **Expired** and sends the `domain-expired` email.
3. Skips a reminder if an open renewal invoice already exists and renewal reminders are configured.

Mail templates used: `domain-expiring` (approaching expiry) and `domain-expired` (past expiry).

The **Domain Reminder History** table on the domain page shows each reminder with its label and sent timestamp:

| Label | When sent |
|-------|-----------|
| 30 days before expiry | 30 days before the expiry date |
| 14 days before expiry | 14 days before the expiry date |
| 7 days before expiry | 7 days before the expiry date |
| 1 day before expiry | 1 day before the expiry date |
| Expired notice | After the expiry date passes |
| Redemption notice | While the domain is in the redemption period |

The **Domain Renewal Reminder Emails** report (under Reports) lists all reminder emails sent across all clients.

## When the registrar refuses

| Error | What to check |
|-------|---------------|
| `REGISTRAR_DOMAIN_UNAVAILABLE` | The domain is already taken or restricted |
| `REGISTRAR_INSUFFICIENT_FUNDS` | Top up the registrar account balance |
| `REGISTRAR_CONTACT_VALIDATION_FAILED` | Update the client's contact details to pass the registrar's validation rules |
| `REGISTRAR_OPERATION_UNSUPPORTED` | This registrar does not support the operation (e.g. ID protection) |
| `REGISTRAR_ORDER_UPSTREAM_FAILED` | The registrar returned an unexpected error; check the Gateway Transaction Log |
| `DOMAIN_REGISTRATION_UPSTREAM_FAILED` | Registration failed at the registrar; check the account balance and domain eligibility |
| `DOMAIN_RENEWAL_UPSTREAM_FAILED` | Renewal failed at the registrar; check balance and domain status |
| `DOMAIN_TRANSFER_UPSTREAM_FAILED` | Transfer failed; check the EPP code and the domain's registrar lock status |
| `DOMAIN_EPP_CODE_UPSTREAM_FAILED` | Could not retrieve the EPP code; check the registrar connection |
| `DOMAIN_PRODUCT_NOT_CONFIGURED` | The installation has no active domain product; create one under Settings → Products with the Domain type |
| `DOMAIN_ALREADY_REGISTERED` | A domain record for this name already exists in the system |
