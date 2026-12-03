# Changelog {#changelog}

What changed in each release, in short. The full list, with every fix, is in [CHANGELOG.md](https://github.com/innovayse/hostpanel/blob/main/CHANGELOG.md) and the [GitHub releases](https://github.com/innovayse/hostpanel/releases).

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
