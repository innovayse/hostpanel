# Changelog {#changelog}

What changed in each release, in short. The full list, with every fix, is in [CHANGELOG.md](https://github.com/innovayse/hostpanel/blob/main/CHANGELOG.md) and the [GitHub releases](https://github.com/innovayse/hostpanel/releases).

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
