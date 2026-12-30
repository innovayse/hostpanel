---
title: Products and pricing
description: "Create and price hosting products in Hostpanel: groups, types, billing cycles and prices per currency, plan specification and hidden products."
keywords: "products, product pricing, billing cycles, plan specification, product groups"
---

# Products and pricing <Label type="admin" />

<DemoLink path="/settings/products" />

Opening a product that does not exist returns `PRODUCT_NOT_FOUND`. Ordering a product that is not Active returns `PRODUCT_NOT_AVAILABLE`. If no base currency has been set up, price lookups return `BASE_CURRENCY_NOT_CONFIGURED`.

## How products are organised

Products are grouped under **product groups**. Each group has a name, a description and an Active/Inactive status. There is no screen to create or edit product groups yet; groups are created by the initial data migration and seeded on a fresh install.

Products inside a group appear together on the storefront.

## The Products screen

Go to **Settings → Products**. Subtitle: "Manage hosting plans and services available for purchase."

**Columns:** Name, Group, Type, Monthly price, Annual price (both in the base currency), a "+" count of other currencies the product is priced in, and Status.

Type part of a name, SKU or slug in the search box to find a product. The **Filters** button narrows the list by group, type and status (active or hidden); applied filters show as chips you can remove. The list is paged, 20 products to a page, in the order you set with the sort order, and the search, the filters and the page stay in the address, so a link or a reload opens the same list. Search treats `%` and `_` as ordinary characters.

### When a change reaches the storefront

A saved change to a product, its prices, its group, its specification lines or a currency is on the next page a guest opens. The portal keeps the guest catalogue in its Redis (`REDIS_CONNECTION`) under a version the API raises after each such change. Without Redis the cache stays in the portal process and is refreshed only by its own lifetime (an hour for products, a minute for specification lines). While a configured Redis cannot be reached, guest pages are read from the API each time. A product that sells out because it reached its service cap also follows that lifetime. Signed-in clients are never served from this cache.

## Product types

| Type | What it represents |
|------|--------------------|
| Shared Hosting | Shared web hosting plan |
| VPS | Virtual private server |
| Dedicated | Dedicated server |
| Email | Mailboxes and mail hosting |
| Domain | The product a domain in the cart is ordered against; priced by TLD Pricing |
| Add-on | An extra attached to another service |
| Backup | Backup storage and restore |
| Digital | A licence, credit pack or digital good delivered by a fulfilment plugin |
| Licence | A software licence bought from a vendor through a licence plugin and bound to the IP address or host name of the client's server |
| Other | Any other or custom service |

<Callout type="note">
A domain order line needs one active **Domain** product to hang off, so an installation that sells domains creates one here: pick the Domain type, a group and a name (for example "Domain Registration"). A domain product has no package, server group, trial, limits or price of its own, so those fields are hidden and the product is saved with the base currency at zero. What a domain costs is set on the <a href="./tld-pricing">TLD Pricing screen</a>. Keep one domain product active; with several, the first by name is used, and with none the storefront answers `DOMAIN_PRODUCT_NOT_CONFIGURED`. Certificates are sold with the **TLS certificate** type (see Certificate products below).
</Callout>

## Create a product

Go to **Settings → Products → Create Product** and fill in the form.

<Steps>
<li>

**Product Type**: choose the type card that matches the service.

</li>
<li>

**Product Group**: select the group this product belongs to. If the group does not exist yet, it can be created through the API for now (`PRODUCT_GROUP_NOT_FOUND`).

</li>
<li>

**Product Name**: the name shown to customers.

</li>
<li>

**Slug (URL)**: the URL path for the product page on the storefront (e.g. `/products/starter`).

</li>
<li>

**Package Name**: the hosting package used when an account is created on the server. Required for provisioned types; leave blank for Add-on, Digital and Other (`PRODUCT_PACKAGE_MISSING` if the provisioner expects it but it is missing). When the **Server Group** holds a server of a virtual server platform, this field becomes a **Plan** list read from that platform, together with an **Image** list (the image a new server is created from, or **No image**) and **Images a client may rebuild from** (tick none to allow every image the platform offers). When the platform lists its locations, **Locations** says where a new server may be created: tick none to leave it to the platform, one to fix it, or several to let the client choose one when ordering (the order page then lists them, and an order with a location the product does not allow or the platform no longer offers is refused with `PRODUCT_LOCATION_INVALID`). When a location names the plans it offers, the **Plan** list keeps the plans every ticked location offers, and a location that does not offer the chosen plan cannot be ticked. If the platform cannot list its plans, the field stays a text box. See [Virtual servers](/servers/provisioning#virtual-servers).

</li>
<li>

**Server Group**: the group of servers the provisioner may use. "None (auto-select by module)" lets the module choose. See [Servers and provisioning](/servers/provisioning).

</li>
<li>

**Description**: a short description shown on the storefront.

</li>
<li>

**Sort order**: position inside the group, lowest first. Products with the same number are sorted by name.

</li>
<li>

**Recommended plan**: tick to show a "Recommended" badge on the storefront. Only one product per group can be recommended; saving this clears the badge from the others.

</li>
<li>

**SKU**: optional unique code used by fulfilment plugins to identify the product (letters, digits, hyphens, underscores or dots, optionally as two such parts separated by one colon such as `plan:pro`; at most 64 characters). The SKU is shown in the public product catalog and is stored in upper case, so `plan:pro` and `PLAN:PRO` are the same SKU.

A product a plugin sells (see [Selling your own products](/developers/write-a-plugin#sales)) has the SKU `{pluginId}:{key}`, which cannot be changed, is bought once and is never renewed. The plugin sets its one price, which the panel shows as one-time: it has no billing cycle, trial or grace period, it cannot be added as an existing service, and a service of it takes no recurring amount or renewal date. A service of such a product has no hosting tools and cannot be cancelled (`SERVICE_ONE_TIME_NOTHING_TO_MANAGE`, 409). While the plugin cannot deliver it (disabled, not configured or removed) the product is not offered and cannot be ordered (`PRODUCT_OFFER_UNAVAILABLE`, 409), and a product whose offer the plugin removed cannot be unhidden (`PRODUCT_OFFER_REMOVED`, 409).

</li>
<li>

**Metadata**: optional JSON object passed to the fulfilment plugin (at most 16 KB).

</li>
<li>

**Grace period (days)**: days a service stays usable after its due date before it is suspended.

</li>
<li>

**Digital service**: turn it on for a product that counts as an electronic service for VAT (hosting, a licence, a domain that counts as one). A consumer in another EU member state is invoiced for such a product at the VAT rate of their own country; see [VAT rates and digital services](/staff/billing#vat-rates-and-digital-services). It is not the same as the product type Digital.

</li>
<li>

**Max active services**: how many services of the product may be live at once (not terminated). An order that is placed but not yet fulfilled holds a place too, and an unpaid order keeps holding it until it is cancelled, so cancel an order that will not be paid to give its place back. When every place is taken the product is sold out: it is left off the storefront and a new order is refused (`ORDER_PRODUCT_SOLD_OUT`). Leave the field empty or 0 for no limit. Lowering the cap below the number already taken leaves the existing services alone and only stops new orders until places are free.

</li>
<li>

**One per client**: a client who already has a live service of the product, or an open order for it, cannot order it again, and one order cannot name it twice (`ORDER_PRODUCT_ONE_PER_CLIENT`).

</li>
<li>

**Hidden**: tick to set the product Inactive and hide it from the order form. An inactive product cannot be ordered (`PRODUCT_NOT_AVAILABLE`).

</li>
<li>

Click **Create Product**.

</li>
</Steps>

<Callout type="note">
When the operator has set <code>Limits__MaxProducts</code> (see <a href="../operators/configuration#instance-limits">Instance limits</a>) and the installation already holds that many products, creating one more is refused with <code>INSTANCE_PRODUCT_LIMIT_REACHED</code> (409). Hidden products count. With no limit set, nothing changes.
</Callout>

## Billing cycles and prices per currency

The pricing grid is part of the product form. It has one row per enabled currency. Each row shows:

| Column | Meaning |
|--------|---------|
| Enabled | Whether this currency is offered for this product |
| Currency | Currency code; the base currency is tagged "Base" |
| Monthly | Price per month |
| Quarterly | Price per three months |
| Semi-annual | Price per six months |
| Annual | Price per year |
| Biennial | Price per two years |

<Callout type="warning">
A blank price makes the product unsellable on that cycle in that currency. Attempting to order such a product returns <code>ORDER_PRODUCT_PRICE_UNAVAILABLE</code>.
</Callout>

There is no setup fee field. Clients billed in a non-base currency pay the price you enter for that currency directly, exchange rates are not applied to product prices.

**Update Product Prices** on the Currencies screen opens a picker where you choose which currencies to recalculate. The selected currencies have their product prices overwritten by converting from the base currency at the stored exchange rate.

## What you can change after creation

You can edit the name, description, slug, package name, sort order, recommended flag, hidden flag and pricing at any time. The product type and group cannot be changed after the product is created.

## The plan specification

In the product list, open the row actions menu for a product and click **Edit specification** to open the Specification dialog.

- **Add a line**: enter a Feature name and a value.
- **Remove a line**: click the remove button on the row.

Feature names line up across products in a comparison table, so use the same spelling for the same feature across products. A name can only appear once per product; a duplicate is refused (`PRODUCT_FEATURE_LABEL_DUPLICATE`). The comparison table on the storefront stays hidden until at least one product in the group has a specification line.

## Licence products

A licence product resells a software licence that the vendor binds to one IP address or host name. It needs an installed, enabled licence plugin and a server for your reseller account at the vendor (its module is the plugin's module), placed in a server group.

1. Create the product with the type **Licence**, pick the server group that holds the reseller account, and choose the vendor product in **Licence product** (the list is read live from the vendor).
2. Set prices as for any product.

When a client orders the product, the order form asks for the IP address or host name of their server. The host checks it on the server side with the same validator the plugins use: private, loopback, reserved and documentation addresses are refused (`LICENCE_BINDING_INVALID`), and a host name is stored in lower case.

**Issuing.** The licence is bought when the order is paid. The service keeps a stable reference that is saved before the vendor is called, and every retry sends the same reference, so a lost answer never buys a second licence. While the vendor cannot be reached or is still issuing, the service stays **Pending** and is retried in the background (only for services of paid orders); staff can also run **Provision** on the service. A service created without an order (for example added by hand) is never bought in the background: provision it yourself once it is paid. A licence service has no hosting details, so the client's setup wizard does not apply to it (`SERVICE_LICENCE_NO_SETUP`).

**Changing the address.** Staff (on the service page) and the owning client (in the client area) can move the licence to another address. The client may do so only for their own active service and at most a few times an hour.

**Suspend, unsuspend and terminate.** Suspending and unsuspending are passed to the vendor. When the plugin answers that the vendor has no suspend (or unsuspend), the host still changes the service on its own side: the service is shown as suspended to staff and the client, and the licence itself keeps running at the vendor. Terminating the service cancels the licence at the vendor, so it stops being billed; a licence that is already gone counts as cancelled.

## Certificate products

A certificate product sells an SSL/TLS certificate from a certificate authority (CA). It needs an installed, enabled certificate plugin and a server for your account at the authority (its module is the plugin's module), placed in a server group.

1. Create the product with the type **TLS certificate** and pick the server group that holds the authority account.
2. Choose the account in **Certificate server**. Only the group's servers served by a plugin are offered, and nothing is chosen for you: the product always orders on the account you picked.
3. Choose the authority's product in **Certificate product** (the list is read live from the account you picked, with its validation level, coverage, number of names, terms and cost). While no server is chosen, or the account cannot list its products, you can type the product id instead.
4. Set prices as for any product.

**Ordering.** When the order is paid the service becomes active and waits for the client. Nothing is bought until the client pastes a certificate signing request (CSR) and chooses how to prove control of the names. The host checks the CSR first: one request whose signature verifies, an RSA key of at least 2048 bits or an elliptic curve key of at least 256 bits, a signature made with SHA-256 or stronger (SHA-1 and weaker are refused), and the names the product allows. A private key pasted by mistake is refused and never stored. A reference is saved before the authority is called, so a lost answer never buys a second certificate.

**Refusals.** When the authority refuses the request, the certificate goes back to the client with a sentence that explains the refusal, and the client sends a corrected CSR.

**Renewal.** When the renewal invoice of a certificate service is paid, the host renews the certificate at the authority automatically, as a new order linked to the previous one, with the same safe reference rule. If the stored CSR no longer passes the checks, or the authority refuses the renewal, the client is asked for a new CSR; the current certificate stays valid until it expires. Staff can also renew from the service page.

**Termination.** Terminating the service always cancels an order that is not issued yet. Whether an issued certificate is also revoked is set in **System Settings, General, Certificates**: *Server default* follows the server configuration (`Certificates:RevokeOnTermination`, keep unless set), *Revoke* or *Keep*. A revocation cannot be undone and is usually not refunded; every change of this choice is written to the activity log.

## Recommended and hidden products

- **Recommended**: only one product per group can carry the Recommended badge. Setting it on a product clears it from all others in the same group.
- **Hidden**: sets the product Inactive and removes it from the storefront order form. An inactive product cannot be ordered by anyone (`PRODUCT_NOT_AVAILABLE`).

## Free trial

A product that has a free trial can be tried by a client without an order or an invoice. The client's portal calls `POST /api/me/services/trial` with `{"productId": 12}`; the answer is `201` with the new service id. The service is created at once: a product without a hosting module is activated immediately (if that activation fails the trial still counts and the service stays Pending for staff to retry), and a hosting trial is set up by the client afterwards, as for any order. A client gets one trial per product; a second try is refused (`ORDER_TRIAL_ALREADY_USED`, 409), and so is a product whose trial is off (`PRODUCT_TRIAL_NOT_AVAILABLE`, 409). An inactive or missing product and a suspended client are refused as for an ordinary order. A trial is given only to a verified email address; a caller whose email is not verified is refused (`TRIAL_EMAIL_NOT_VERIFIED`, 403), so throwaway accounts cannot take the same trial again. The trial days count from the activation of the service, not from the start: a hosting trial the client has not set up yet shows no `trialEndsAt`, and the end is set when the setup activates the service.

The service lists and the service detail show `trialStatus`, `trialEndsAt` and `trialDaysLeft`, and the public catalogue (`GET /api/public/products`) shows `trialEnabled` and `trialDays`. A trial service is left out of renewal invoicing, renewal reminders, overdue suspension and automatic termination. A trial service is ended by the daily **Process Trials** job (see <a href="./currencies#the-daily-billing-jobs">the daily billing jobs</a>), which runs at 06:00 UTC.

### Setting up a trial and where it shows

The product form has a **Free trial** section: whether it is on, **Trial length (days)**, **Email reminders before the trial ends**, the grace period after the trial and whether the trial converts to a paid service. Reminders are added one at a time as a number of days before the end, at most five; each shows as a chip you can remove, and a line under the field says on which days of the trial the emails go out.

- **Client portal**: a plan that offers a trial has the **Start free trial** button. It opens the configure page without a billing cycle or a price to pay; a guest signs in first and comes back. The service list, the dashboard and the service page mark a trial and its remaining days, and a running trial of a set-up service has **Upgrade to paid**, behind a confirmation.
- **Admin panel**: the service lists mark trials and can be filtered by trial state, the dashboard card **Trials ending soon** lists the trials that end in the next 7 days, and those just ended that wait for the daily job (`GET /api/services/trials/expiring`), and a client's service page has **Convert to paid** and **End trial**, each behind a confirmation.

### How a trial ends

`trialStatus` is one of `Active`, `AwaitingPayment`, `ConvertedToPaid` and `Terminated`.

- **Reminders**: on each reminder day set on the product (the days are copied to the service when the trial starts), the client gets the `trial-ending` email once. The email states the whole days really left (rounded up), so a reminder day longer than the trial says how long the trial has, not the reminder day.
- **Conversion**: when the trial ends and the product converts automatically, a renewal invoice for the first paid period is raised, due after the product's grace days, and the client gets the `trial-converted` email once the invoice is raised. If Billing refuses to raise it, no email is sent until a later run raises the invoice. The status is `AwaitingPayment`. The invoice is not charged automatically: the client pays it. Once it is paid the status is `ConvertedToPaid` and the service renews as usual, on the day of the month its first paid period started (the trial end), not the day it was ordered. A client who paid just before the grace ended keeps the service. Renewal reminders on the conversion invoice are sent only for thresholds shorter than the grace period.
- **Grace period 0**: the conversion invoice is due at once, and a trial whose invoice is still unpaid is terminated at the next daily run.
- **Termination**: a trial without automatic conversion is terminated at its end, and so is a conversion invoice still unpaid after the grace period. A trial whose service is not Active at its end (for example one staff suspended) is terminated without an invoice. A hosting trial the client has not set up has no end date yet, so the daily job leaves it as it is. A trial cancelled at the end of the billing period ends without an invoice. A conversion invoice that took only part of its payment cannot be cancelled: the trial is terminated anyway and the invoice is left for staff to settle. If Billing refuses to raise the conversion invoice (for example, the client is suspended), the daily job tries again each day; if the invoice is still not raised when the grace period ends, the trial is terminated then, with no invoice. Each termination sets the status `Terminated` and sends the `trial-ended` email.
- **Early upgrade**: a client can upgrade a running trial from the portal (`POST /api/me/services/{id}/upgrade-trial`). The trial ends at once, the first paid period starts now, and the invoice is due after the grace days, but never before the day the trial would have ended, so the client keeps every trial day promised.
- **Staff**: `POST /api/services/{id}/convert-trial` converts a running trial now, and `POST /api/services/{id}/terminate-trial` ends it and cancels its unpaid conversion invoice. Both answer `SERVICE_NOT_IN_TRIAL` (409) for a service that is not in a running trial. Converting also answers `CANCELLATION_ALREADY_PENDING` (409) when a cancellation of the service is pending, and `SERVICE_NOT_ACTIVE` (400) when the service is not Active; terminating answers `INVOICE_CANCEL_NOT_ALLOWED` (400) when the conversion invoice is paid or its payment is pending. Converting a trial that already awaits payment succeeds and changes nothing.
- **Due date**: while a trial is running or awaiting payment, its next due date cannot be changed on the service's billing terms (`SERVICE_TRIAL_DUE_DATE_FIXED`, 409); the other terms can. The form sends the date without the time of day, so the same date is accepted and the exact due date is kept.

## Product bundles

A **product bundle** sells several products together as one offer, for example a hosting plan with a mailbox, optionally with a domain registration, at a discount. The bundle is a recipe for an order: the client orders the bundle, and the order contains one line per product, plus a domain line when the bundle includes a domain.

Go to **Settings → Product bundles**. The list shows each bundle's name, its products, the included domain, the discount and its status.

### What a bundle is made of

- **Products**: one or more catalogue products. Exactly one is the **primary product**; the bundle needs one, and no more. A product can appear in a bundle only once. A domain product cannot be a component (`PRODUCT_BUNDLE_DOMAIN_PRODUCT_NOT_ALLOWED`).
- **Domain registration**: optional, and not a component. The price of a domain depends on the TLD the client picks, so the bundle records only that a registration is included and for how many **years** (1 to 10). The client chooses the domain name when ordering, and the registration period is always the bundle's: the client cannot shorten it or buy a longer one at the bundle price. The domain line is priced from the <a href="./tld-pricing">TLD pricing</a> when the order is placed.
- **Discount**: see below.

### Create a bundle

Go to **Settings → Product bundles → Create bundle** and fill in the form.

<Steps>
<li>

**Name** and **Description**: what the client sees for the bundle. The name is required.

</li>
<li>

**Sort order**: position in the list, lowest first.

</li>
<li>

**Products**: click **Add a product**, pick a product from the list and repeat for each product. Use the radio button on a row to mark the **primary product**. A product already picked on another row is not offered again.

</li>
<li>

**Includes a domain registration**: switch on to include a domain, then set the **Years of registration**.

</li>
<li>

**Discount**: choose a type and, unless it is "No discount", the amount.

</li>
<li>

Click **Save**. A new bundle is created active.

</li>
</Steps>

When you edit a bundle, an **Active** switch appears. Saving replaces the bundle's details and products. A refused save shows the reason in the dialog, for example `PRODUCT_BUNDLE_PRIMARY_INVALID` (not exactly one primary product), `PRODUCT_BUNDLE_ITEM_DUPLICATE` (a product twice), `PRODUCT_BUNDLE_ITEMS_REQUIRED` (no product), `PRODUCT_BUNDLE_DOMAIN_TERM_INVALID` (the years do not fit) or `PRODUCT_BUNDLE_DISCOUNT_INVALID` (the discount type, amount and currency do not agree).

### Discount types

| Type | Meaning |
|------|---------|
| No discount | The bundle costs what its parts cost |
| Percentage | A percentage from 0 to 100 |
| Fixed amount | A fixed sum in a currency you choose, the discount currency |

### How the discount is applied

- The discount is taken off the order lines when the order is placed, the domain line included, so the order, its invoice and the services it creates all carry the final price.
- A **percentage** comes off every line. A **fixed amount** is spread over the lines in proportion to their prices; the shares are rounded cumulatively to the currency's smallest unit, so the line discounts add up exactly to the total discount. The discount is capped at the subtotal, so a line never goes below zero. When the client is billed in a currency other than the discount currency, the fixed amount is converted at the stored exchange rate first.
- The bundle discount applies **on top of** the client group discount: the prices it works on already carry the group's discount, so a client in a discounted group keeps it inside a bundle.
- Tax is computed on the discounted line.
- Invoice lines name the bundle: each line's description ends with the bundle's name in brackets.

### Inactive bundles, deleting and orders

An inactive bundle is hidden from the storefront and cannot be ordered (`PRODUCT_BUNDLE_NOT_AVAILABLE`). Deleting a bundle does not touch the orders placed from it: they are kept and lose the link to the bundle. The order's detail screen shows the **Product bundle** the order was placed from, while the bundle still exists.

## Not available yet

**Service Addons** and **Promotions** are placeholder screens and are not functional.
