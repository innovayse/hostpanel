# Changelog {#changelog}

What changed in each release, in short. The full list, with every fix, is in [CHANGELOG.md](https://github.com/innovayse/hostpanel/blob/main/CHANGELOG.md) and the [GitHub releases](https://github.com/innovayse/hostpanel/releases).

## 0.12.2 (2026-12-05) {#v0-12-2}

**Changed**

- Vendor-neutral defaults: storefront browser keys are `hostpanel_cart`, `hostpanel_cart_bundle` and `hostpanel_currency` (a saved cart and currency are not carried over), and `JWT_ISSUER`/`JWT_AUDIENCE` default to `hostpanel-api`/`hostpanel-clients`. Set these in `.env` to keep earlier values.
- The example environment names the database `hostpanel_dev` (`POSTGRES_DB`).
- The platform overlay joins the Docker network named by `PLATFORM_NETWORK` (default `hostpanel_network`).
- The admin documentation link examples use a neutral `docs.example.com` address.

**Fixed**

- Documentation: the content of a step stays in one column, and wide code no longer makes the page scroll sideways (checked on all pages at 1920, 1280 and 390 px).

**Upgrade notes**

- Visitors lose a saved cart and chosen currency once after the upgrade.
- If `JWT_ISSUER` and `JWT_AUDIENCE` are not set in `.env`, everyone signs in again once; set them to the old values to avoid that.
- If you use the platform overlay, set `PLATFORM_NETWORK` to the network your services already use.

## 0.12.1 (2026-12-04) {#v0-12-1}

**Added**

- Free trials in the client portal and the admin panel: trial badge, days left, early upgrade, expiring trials on the dashboard.

**Changed**

- The guest catalogue of the portal is cached in Redis and shared by every copy of the portal.

**Fixed**

- Client portal: long Armenian and Russian buttons and headings no longer widen the page on a phone.
- Client portal: `/client` opens the dashboard; sign-on opens in the visitor's language.
- Client portal: public pages no longer show the "not signed in" notice or gain `?signin=required` after a background sign-on check.
- Client portal: error pages carry the right page language; the footer shows **About us** only when an About text is set.
- Admin: a slow first load says so and offers Reload; the session check retries a stalled request.
- Admin: plugin categories and a few settings labels are translated.

## 0.12.0 (2026-12-03) {#v0-12-0}

**Added**

- A plugin badge can take its colour from the plugin's own reply (`toneWhen`, SDK 3.20.0).
- Installing a plugin whose per-server settings are declared wrongly is refused with a clear reason.
- Licence and TLS certificate products, sold through licence and certificate plugins.
- Notification channel plugins and accounting sync plugins, each fed by its own outbox.
- External sign-in through sign-in plugins, with linking from the profile page.
- Reseller accounts, per-server plugin settings, virtual server locations, SSH-key-only servers, force power off and scheduled terminate.
- Phone numbers are validated and stored in E.164.

**Changed**

- On an invoice, the claim link of a pending gateway refund shows the host it opens.
- Analytics is vendor-neutral: set an analytics script address instead of a Google Tag Manager id.
- The shipped edges route `/api/portal/*` to the client portal.

**Removed**

- The built-in cPanel/WHM and MaxMind integrations; install the `cpanel` and `maxmind-minfraud` plugins before upgrading.

**Fixed**

- Every alternative name of a pasted certificate signing request is read and ordered, not only the common name; its signature is still verified, and malformed names are refused.
- The client data export lists consents in a fixed order.
- A gateway order read no longer mistakes another payment on the invoice for the payment of its own gateway session.

## 0.11.1 (2026-12-03) {#v0-11-1}

**Fixed**

- Updating an official plugin from the registry no longer fails with "signed with a key that this server does not trust". The server now also trusts `official-innovayse-2026c`, the key official plugins are signed with since November 2026.

## 0.11.0 (2026-12-02) {#v0-11-0}

**New**

- **Virtual servers.** Plugins for virtual server platforms now create, suspend, resume and remove servers for orders. Clients start, stop, reboot and rebuild their server and open its console from the client area. Staff choose the plan and the images from the platform's own lists.
- **Installation limits.** An operator can cap the number of clients and products one installation holds (`Limits__MaxClients`, `Limits__MaxProducts`). See [Configuration](../operators/configuration#instance-limits).
- **Taxes.** A default tax rule, tax types, and prices that already include tax.
- **Currencies.** A client chooses their billing currency, and an exchange rate set by hand stays as set.
- **Plugins.** Plugins can read product names (SDK 3.18.0), use their settings' default values, and ask for confirmation before a form is sent.

**Changed**

- The admin sidebar section with the pages plugins add is called **Apps**.
- The admin account menu holds only **Settings** and **Sign out**. The language and theme are in the top bar.
- Free trial days count from the activation of the service, and a trial needs a verified email address.
- Accounts on a plain Linux server are isolated from each other.

**Fixed**

- The phone menu of the client area keeps focus, and the client area keeps the reader's language on every link.
- Bundle order pages and the cover art of classic storefront product cards show again.
- A failed plugin install says so clearly.
