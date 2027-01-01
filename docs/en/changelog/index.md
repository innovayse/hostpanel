# Changelog {#changelog}

What changed in each release, in short. The full list, with every fix, is in [CHANGELOG.md](https://github.com/innovayse/hostpanel/blob/main/CHANGELOG.md) and the [GitHub releases](https://github.com/innovayse/hostpanel/releases).

## 0.23.1 (2027-01-01) {#v0-23-1}

**Fixed**

- A credit note with a gateway refund is issued when the gateway pays the refund out later. It waits as Issued, becomes Applied when the refund is paid out, and is voided when the refund ends without a payout.
- In the admin panel the buttons beside a field, such as Replace and Clear of a stored secret, have the height of that field.

**Upgrade notes**

- One database migration (`AddPendingRefundCreditNote`), applied by the API on startup, and no new setting.

## 0.23.0 (2026-12-30) {#v0-23-0}

**Added**

- A plugin can sell its own one-off products, such as packs of credits, through the normal checkout and invoices. The admin panel shows this access when the plugin is installed. The products are on sale only while the plugin can deliver them.
- A plugin of any type can be told about paid, refunded and lapsed invoices, so it can deliver what it sells.
- The Fulfilment tab of an invoice says when a delivery waits for its plugin. While that plugin is unavailable, the invoice cannot be refunded.
- For plugin developers: SDK 3.24.0 adds the `fulfilment` capability, the `sales` access and `IPluginHostSalesApi`.

**Fixed**

- A credit note with a gateway refund is refused when a plugin allows only a smaller refund. Before, the note recorded the full amount although less went back.
- A fulfilment plugin is told about every refund of an invoice, not only the first one.
- The Fulfilment tab and the transaction history of an invoice show a plugin's reason in full, in the language of the admin who refunds.
- Dates, amounts and badges in the tables of plugin pages are no longer cut.
- A link in a plugin page shows one icon, and the external-link mark only when it leaves the panel.
- The service of a product sold by a plugin no longer shows hosting tools, such as usage, password, SSH keys and plan change.

**Upgrade notes**

- One database migration (`AddPluginSales`), applied by the API on startup, and no new setting.
- A plugin of the `Fulfilment` type is now called once per further refund, with `RefundedAmount` the total refunded so far. A plugin that deducts this amount on every call must deduct only the difference.
- A plugin that uses the new access or capability must set `minHostVersion` to 0.23.0.

## 0.22.3 (2026-12-29) {#v0-22-3}

**Fixed**

- On a demo installation a renewal adds the ordered years to the current expiry date of the domain.
- The invoice of a domain renewal or transfer says so, instead of "Domain Registration".
- The portal keeps your language after signing in and when you open the invoice of a domain renewal or transfer.

**Upgrade notes**

- No database migration and no new setting. Invoices already issued keep their text.

## 0.22.2 (2026-12-29) {#v0-22-2}

**Fixed**

- On a demo installation the sample domains can be renewed for 1 to 3 years.
- On a demo installation the domains of customers billed in euros have a realistic price.

**Upgrade notes**

- No database migration and no new setting.

## 0.22.1 (2026-12-29) {#v0-22-1}

**Fixed**

- On a demo installation you can place orders, domain renewals and domain transfers. They are paid by bank transfer, with fictional bank details.
- The period of a domain in the cart and at checkout is in the language of the page.

**Upgrade notes**

- No database migration and no new setting.

## 0.22.0 (2026-12-29) {#v0-22-0}

**Added**

- On a domain you can state, for each administrative, technical and financial contact, whether the details may be sent to the registrar and the registry and whether they may be published in WHOIS. Staff see the answers and the date. The WHOIS answer is a record only and is not sent to the registrar.
- Saving the registrant of a domain also sends the contacts that may be shared to the registrar. Saving the contacts alone does not.
- Checkout and the domain transfer have a domain contacts block. You are all three contacts unless you name other people. The contacts are stored on the domain, and the ones that may be sent go to the registrar with the registration or transfer.
- API: `PUT /api/me/domains/{id}/contacts` takes the optional `shareWithRegistry` and `publishInWhois` per contact, both off when absent; the reads also answer `shareConsentAt`.
- API: `POST /api/orders` and `/api/me/domains/transfer-order` take an optional `domainContacts` with all three roles. The client data export lists them on the order.

**Fixed**

- Saving the registrant no longer replaces the other contacts at the registrar with the registrant when they may be shared.
- On phones, checkboxes in the client portal are level with their label.

**Upgrade notes**

- Two database migrations, applied by the API on startup. `AddDomainRoleContactConsent` adds two columns; nobody has agreed to anything until the contacts are saved again. `AddOrderDomainContacts` adds a table; existing orders name no contacts.
- No new setting.

## 0.21.0 (2026-12-28) {#v0-21-0}

**Added**

- On a domain you can save the administrative, technical and financial contacts. They are kept in the panel and not sent to the registrar; staff see them on the domain.
- Checkout, domain renewal and domain transfer have a payer block. The payer is shown on the invoice of an order, where it can be corrected, and staff see it on the order.
- API: `GET`/`PUT /api/me/domains/{id}/contacts`, `GET /api/domains/{id}/contacts`, `GET`/`PUT /api/me/invoices/{id}/payer`. `POST /api/orders`, `/api/me/domains/{id}/renew` and `/api/me/domains/transfer-order` take an optional `payer`; without it the account's details are recorded.
- The client data export has an orders section, with the payer of each order, and lists the contacts of each domain.

**Fixed**

- Checkout no longer shows the name of a domain on its own when its registry asks for no extra details.
- On a demo installation the notice at the top of the sign-in pages no longer covers the page or its buttons.

**Upgrade notes**

- One database migration, applied by the API on startup: `AddDomainRoleContactsAndOrderPayer` adds a table and four empty columns. Existing orders have no payer.
- No new setting.

## 0.20.0 (2026-12-28) {#v0-20-0}

**Added**

- A plugin can put the pages of its preview in groups, such as the site and its admin. A menu chooses the group, and the switch beside it chooses the live page or the preview.

**Fixed**

- The preview of a plugin no longer shows "404" after a new version of the site.
- In a page the client works in, the plugin's note no longer covers the page's buttons.
- On a phone the bar above a plugin's preview stays on one row.

**Upgrade notes**

- No database migration and no new setting.
- A plugin that uses the groups must ask for Hostpanel 0.20.0 or later.

## 0.19.0 (2026-12-28) {#v0-19-0}

**Added**

- A plugin can show a page the client works in beside its previews, such as the admin of the client's own site. The client signs in and saves there without leaving the panel.
- When something is selected on a plugin's preview, the chat can offer buttons for what to do with it. A button starts the message; the client finishes and sends it.

**Upgrade notes**

- No database migration and no new setting.
- A plugin that uses these must ask for Hostpanel 0.19.0 or later.

## 0.18.2 (2026-12-28) {#v0-18-2}

**Changed**

- The chat of a plugin in the client area shows the plugin's own icon beside each reply, on the first screen of an empty chat and on the note over the preview.
- While a reply is on its way the chat says all the time whether the assistant is thinking or writing, and for how long, instead of three moving dots.
- A reply is written out evenly. A short one used to jump onto the page whole.

**Upgrade notes**

- No database migration and no new setting.

## 0.18.1 (2026-12-28) {#v0-18-1}

**Fixed**

- On a phone the header of the public pages stays on one row when a client is signed in.
- On a phone the labels of the counters on the client dashboard no longer break in the middle of a word.

**Upgrade notes**

- No database migration and no new setting.

## 0.18.0 (2026-12-28) {#v0-18-0}

**Changed**

- "Open webmail" opens the address you set for the server. It used to point at one fixed port, which only one control panel uses.

**Fixed**

- In dark mode an open tab on a plugin's workspace page scrolls with a thin dark bar instead of a white one.
- A paid invoice always names the payment method it was really paid with. Saving the options of an invoice no longer sets a method nobody chose. Invoices paid earlier keep the method they have.

**Upgrade notes**

- One database migration, applied by the API on startup.
- Fill in **Webmail address** on each server whose clients use webmail (Servers, edit the server, General). Until then "Open webmail" is not shown for it. On cPanel the address is usually `https://<server>:2096`.

## 0.17.0 (2026-12-28) {#v0-17-0}

**Added**

- The preview on a plugin's page opens in full screen, with the switches for the version and the screen size at hand.
- Invitations that were not accepted yet are listed for the client and for staff. You can send one again or cancel it.
- The "Your Service is Ready" email now tells the client the product, the domain, the username, the panel address and the name servers.
- With single sign-on, "Last login" is filled in. People who have not signed in since the upgrade show as "Unknown".

**Changed**

- A plugin's workspace page has more room: less used actions moved into menus, the chat has more space, and everything fits on a phone and a tablet.

**Fixed**

- Number fields in the client area have clear minus and plus buttons and no longer accept a negative number where it makes no sense. Empty fields of plugin forms show a hint.
- Switching tabs on a plugin's workspace page no longer squeezes the content or shows two scrollbars.
- A service that has ended, or will end with its period, shows that date instead of a next payment.
- An answered ticket is no longer counted as open.
- Screen readers announce checkboxes and radio buttons once.
- Staff see the real order number on a service, and an invoice paid by bank transfer shows its payment method.

**Upgrade notes**

- One database migration runs when the API starts. There is no new setting.
- The migration updates the text of the "Your Service is Ready" email only if you never changed it. If you did, see the new placeholders in [Email templates](../staff/email-templates.md).

## 0.16.4 (2026-12-27) {#v0-16-4}

**Changed**

- The chat on a plugin's page in the client area is easier to read. A reply uses the whole width, finished steps fold to one line, and suggestions are no longer cut off. On a phone the browser no longer zooms when you start typing.

**Fixed**

- The preview on a plugin's page opens the version that exists. A site that was built and not yet published shows at once, instead of an empty "Live" tab.
- After an immediate cancellation the service page shows that the service has ended. It no longer offers the panel, mail, the password or another cancellation.

**Upgrade notes**

- No database migration and no new setting.

## 0.16.3 (2026-12-27) {#v0-16-3}

**Changed**

- Staff are no longer alerted when a client picks a username that is already in use: the client picks another one.

**Fixed**

- A client whose username is already in use on the server is taken back to that field and asked for another one, instead of being told to wait for staff. The domain and the password stay as typed.

**Upgrade notes**

- No database migration and no new setting.
- For API users: a username found in use before the account is created is now answered with `PROVISIONING_USERNAME_TAKEN` (409). `PROVISIONING_ACCOUNT_CONFLICT` stays for an account met during the create, so handle both.

## 0.16.2 (2026-12-27) {#v0-16-2}

This is a security release. Upgrade if clients can order hosting on your installation.

**Security**

- A client can no longer get a hosting account that is not theirs by entering its username and domain in the setup.

**Fixed**

- When a server is slow to create an account and the client repeats the setup, the password they typed is the one that works.
- Creating an account may take up to two minutes, and it goes on when the client closes the page.
- A repeated setup asks only for the password; the domain and the username are kept.
- A plugin that changes something on a slow server gets two minutes instead of 30 seconds, so its work is no longer cut off half way.

**Upgrade notes**

- One database migration, applied on startup.
- One new optional setting, `PluginApi__ChangeCallTimeoutSeconds` (120 seconds). If you run a proxy of your own in front of the panel, let it wait longer than that on `/api/`. The shipped nginx and Caddy configurations already do.
- A service left Pending by an unconfirmed create in an earlier version may now answer that the account name is in use. Check that the account is the client's and add it as an existing service.

## 0.16.1 (2026-12-26) {#v0-16-1}

**Added**

- A plugin can finish a job that takes several steps after one click: the page goes on by itself and shows the step under way. Developers: see `repeatUntil` in [Write a plugin](../developers/write-a-plugin.md).

**Fixed**

- The setup page no longer shows "not available" for a moment when a finished setup opens the service.
- Plugin pages have no empty space where a part is hidden.
- Every tab of a plugin page stays visible beside its buttons, on a phone too.

**Upgrade notes**

- No database migration and no new setting.

## 0.16.0 (2026-12-26) {#v0-16-0}

**Added**

- You can dictate a message to a plugin's chat: the text appears while you speak, and you send it yourself. It works in chats whose plugin supports it.
- Staff and clients can withdraw a cancellation request.
- Clients get an email when their service is suspended, unsuspended or terminated, and the activity log keeps the reason.
- An email that failed for a temporary reason is sent again by itself. Staff are alerted about a permanent failure and can resend the email.
- In the client portal, quick search (Ctrl K) finds services, domains, invoices and tickets, and every page has its own browser title.

**Fixed**

- Withdrawing or deleting a cancellation request really stops the termination of the service.
- A cancelled service shows when it ends instead of when it renews.
- A line can be removed from an invoice again.
- A product price of 0 is saved as free, not as "not sold".
- An invoice awaiting a bank transfer counts as unpaid everywhere in the portal, and the counts in the bell and the side menu are the same on every page.
- A new client's first service shows right after the order, and an order's invoice is listed on the service it paid for.
- Names, numbers and buttons in the portal are no longer cut or covered on phones and tablets, and Armenian dates tell January and June apart.

**Upgrade notes**

- One database migration runs by itself when the API starts.
- The API refuses to start when `EMAIL_TO`, `DEPARTMENT_SUPPORT_EMAIL` or the sender address is malformed. Check them in `docker/.env` first.
- A form of your own that posts to `/api/contact` must now send `consent: true`.
- A product that should be free but was saved as "not sold" has to be saved again with 0.

## 0.15.4 (2026-12-19) {#v0-15-4}

**Fixed**

- The chat button no longer covers the bottom of the open menu on a phone.

## 0.15.3 (2026-12-19) {#v0-15-3}

**Fixed**

- A wide logo with a tagline is no longer shrunk in the storefront header and footer.
- With single sign-on, a deploy no longer signs everyone out: the session keys are kept in the database. You can encrypt them with a certificate of your own.
- The demo answers the hosting info of a service at once again, and uses its demo panel, registrar and payment instead of real ones.
- A request refused by a business rule is logged as a warning, not an error.

**Changed**

- On a phone or tablet the storefront menu opens from the bottom of the screen, and the light/dark switch is inside it.

**Upgrade notes**

- No database migration. With single sign-on everyone is signed out once by this upgrade.
- Optional: `DATA_PROTECTION_CERTIFICATE` and `DATA_PROTECTION_CERTIFICATE_PASSWORD` in `docker/.env` encrypt the stored keys (see `docker/.env.example`). Keep the same certificate across deploys.

## 0.15.2 (2026-12-19) {#v0-15-2}

**Added**

- Share cards from your logo. Uploading a light or dark logo in System Settings → Appearance → Branding also creates the images social networks show when someone shares your storefront: a wide card (1200x630) and a square one (1200x1200).

**Changed**

- The installable app's name follows your site name (System Settings → General → Site name) instead of always reading Hostpanel.
- The home page's description is your tagline when you set one.

**Upgrade notes**

- No database migration. Upload your logo again in System Settings → Appearance → Branding to create its share cards.

## 0.15.1 (2026-12-18) {#v0-15-1}

**Fixed**

- A payment gateway you disabled no longer fills the log with errors. An unpaid invoice that still holds a payment session of that gateway is now logged as a warning, and it settles by itself once you enable the gateway again.

**Upgrade notes**

- No database migration and no configuration change.

## 0.15.0 (2026-12-18) {#v0-15-0}

**Added**

- Shared zones (System Settings → Hosting): list the zones you hand out one name of per service, such as `sites.example.net`. A plugin then puts a site's stage next to its domain (`shop-stage.sites.example.net` for `shop.sites.example.net`), which your wildcard DNS record and certificate already cover, and the builder can show it.

**Upgrade notes**

- No database migration. The new setting starts empty, which keeps today's behaviour.
- Plugins built on SDK 3.22.0 need this release.

## 0.14.7 (2026-12-15) {#v0-14-7}

**Fixed**

- Guests at checkout see the payment methods of the currency they chose. Before, the list was for the base currency, so a gateway that charges only another currency was missing.

**Upgrade notes**

- No database migration and no configuration change.

## 0.14.6 (2026-12-15) {#v0-14-6}

**Fixed**

- The accepted card logos follow the light or dark theme: no more white panel on a dark page. Logos you added yourself keep a light ground there.

**Upgrade notes**

- No database migration and no configuration change.

## 0.14.5 (2026-12-15) {#v0-14-5}

**Changed**

- Every amount in the client portal shows its currency code (`$2.99 USD`, `1,078 ֏ AMD`), from the storefront to invoices. A currency whose prefix or suffix already is the code does not repeat it.
- The line before the pay button states the total and how it is paid (by card, online or by bank transfer) and no longer names the payment processor.

**Upgrade notes**

- No database migration and no configuration change.

## 0.14.4 (2026-12-15) {#v0-14-4}

**Fixed**

- The accepted card logos are drawn at an even size in the footer and beside the pay button; ArCa and Visa used to overpower Mastercard.

**Upgrade notes**

- No database migration and no configuration change.

## 0.14.3 (2026-12-15) {#v0-14-3}

**Added**

- The Visa, Mastercard and ArCa logos ship with the storefront; other schemes' logos are still yours to add.

**Changed**

- The broker, Redis and edge proxy containers have fixed names such as `hostpanel-rabbitmq` and `hostpanel-redis`.

**Fixed**

- The company name and registered address can be written in every language. The footer shows them in the visitor's language, and the seller name on invoice and credit note PDFs follows the client's language.
- A card logo whose file is missing is hidden instead of showing a broken image.

**Upgrade notes**

- No database migration and no configuration change; the new language fields appear empty after the first start.
- The existing company name and address stay as the default (English) value, shown in every language without its own. If they are not in English, copy them to their own language tab in **Settings → General → Company** and write the English ones in the first tab.

## 0.14.2 (2026-12-14) {#v0-14-2}

**Added**

- Footer legal line with your registered company name, tax ID and address, accepted card logos in the footer and at checkout, and a checkout note naming the amount, its currency and the payment provider, with a link to the new "Payment card data" section of the privacy policy. All set by the operator in the admin.

**Changed**

- Client portal addresses no longer start with `/client`: `/dashboard`, `/invoices`, `/services` and so on; your domains are at `/my-domains`. Old `/client/...` links redirect to the new pages.
- Language switcher: one button opens a dialog with all languages, instead of a dropdown list.
- On phones every menu and picker opens as a sheet from the bottom of the screen; drag it down or tap outside to close. The theme switch and the language picker sit on one row in the mobile menu.
- Client "My services" page has the same header band with figures as Invoices and Domains.
- All shared UI components use the new design colours, surfaces and focus rings, in light and dark mode.
- Every client portal page, the sidebar, the top bar and the menus follow the new design too.
- Form fields stand out from the card they sit in, and alerts, badges and messages use the new design colours.

**Fixed**

- On phones every table shows its rows as cards, each value with its label.
- The register / transfer switch looks the same on the domain search and the transfer page.
- The loading spinner is centred on phone screens.
- On phones the domain and hosting heroes are wider, with the trust chips two per row.
- On phones: round Register / Transfer switch, no extra line around the domain search, even menu buttons, and the sign-in form at the top of the screen.
- On phones: tables, tabs, tiles and small links are easier to read and tap, header buttons are the same size, and the locked currency tooltip points at its button.
- A signed-in customer always sees prices with the right currency sign.
- The aurora header stays on one row on desktop in every language.
- Prices are always shown in the currency they were priced in; a price is never displayed with another currency's sign.
- On phones, card links, the dashboard domain search and dialog buttons are easier to tap, and cards use tighter padding.
- Row menus (such as "…" on an invoice) are no longer cut off by the table.
- Scrollbars no longer show arrow buttons.
- On phones, buttons, links, fields and switches are easier to tap (44px), the top bar controls are the same size, and headings and figures fit narrow screens.

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.
- Old `/client/...` addresses redirect permanently (301) to the new ones, in every language; e-mails link to the new ones. The SSO callback did not move. Update `/client/...` links in custom e-mail templates or proxy rules when convenient.
- `UiLanguageSwitcher` no longer takes `placement` or `align`; remove them from custom templates.
- `UiDialog` no longer takes `sheet`; pass `phone-layout="card"` instead of `:sheet="false"` in custom templates.

## 0.14.1 (2026-12-13) {#v0-14-1}

**Fixed**

- Client dashboard on phones: the "My services" cards now fit the screen instead of making the page scroll sideways.
- Client portal: pages open faster on the first load. Only the messages of the current language (and English as the fallback) are loaded, in parallel; another language loads when the reader switches to it.
- Aurora template on phones: the header fits on one row; the language and currency pickers are in the menu.

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.

## 0.14.0 (2026-12-13) {#v0-14-0}

**Changed**

- The client portal, the storefront and the sign-in pages have a new design, in light and dark mode: the client area, services, products, hosting and domains, checkout, support, legal and account pages. Ordering now happens inside the client area.
- Plugin forms use the new card: two or more one-line fields sit side by side on wider screens, and a field shows a placeholder only when the plugin gives one.

**Fixed**

- Admin panel on phones: selects, the date-time picker, the search button and small buttons are now as high as text inputs.
- Client portal: the bundle billing-cycle list no longer hides behind the next card, and dialogs keep keyboard focus on visible controls only.

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.
- Only the client portal and the admin panel change; the API, the SSH agent and the plugin SDK stay as in 0.13.0.

## 0.13.0 (2026-12-10) {#v0-13-0}

**Added**

- Plugins can declare `frameSubdomains` (SDK 3.21.0), for example `["preview"]`: a plugin's preview block may then frame `https://<label>.<domain>` for the customer's own service domains, such as a private preview at `preview.example.com`. The plugin chooses only the label, never the domain, so it can frame nothing outside the customer's own services on products bound to it. A malformed list is refused at install with `PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID`.

**Fixed**

- SSH key agent 1.10.0: creating a website for an account that is already jailed now refreshes its jail with the tools and PHP versions the server's provider lists, so a PHP version installed after the account got its SSH key reaches the jail. Before, deploys over the customer's jailed SSH failed with "missing on the hosting account".

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.
- On every server with the SSH agent, run the install command shown in the server's SSH settings (step 2) again to update it to 1.10.0.
- A host older than 0.13.0 ignores `frameSubdomains`, so a plugin that declares it still installs there, only without the extra frame origins.

## 0.12.5 (2026-12-08) {#v0-12-5}

**Fixed**

- SSH key agent, websites with a link root: the link point is now the parent of the docroot's last component (`sites/live/current` for `sites/live/current/public`), the symlink deploys switch. Before, the agent created it as a real directory, so the first deploy failed. An empty directory left there by older agents is removed on the next call, so existing sites heal; a directory with content is never touched. Removing such a website no longer removes the deployer's link.
- SSH key agent installer: upgrading over an existing `agent.conf` now adds every `[agent]` key the server's profile defines that the file lacks, and prints the keys added; values already in the file are never changed. Before, a server upgraded to agent 1.9.0 with jail enrolment on failed every SSH key add ("jail_sections is empty"), breaking the customer SSH keys page and AI Sites. `install.sh --check` now warns when a key is missing.

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.
- Both fixes are in the SSH key agent. On every server with the agent, run the install command shown in the server's SSH settings (step 2) again: it updates the agent and its helpers in place and adds the missing `agent.conf` keys, keeping your values.

## 0.12.4 (2026-12-07) {#v0-12-4}

**Fixed**

- Admin, server SSH settings: testing the agent now says when the agent that answered is older than the one HostPanel serves for the server's profile, and tells you to run the install command again to update it in place. Before, an old agent showed only "Agent reachable" while lacking newer operations, so plugins saw websites and databases as unavailable.
- SSH key agent bundle of a plugin's profile: after a plugin is updated or reloaded in place, the bundle now holds the new plugin's profile and helpers instead of the one packed on the first request.

**Upgrade notes**

- No database migration and no configuration change; the deploy is the usual rolling update.
- A server whose SSH agent was installed before this release keeps working. To get the newer agent operations and clear the "agent is older" warning, run the install command shown in the server's SSH settings (step 2) again; it updates the agent in place.
- A plugin updated or reloaded in place is now picked up by the agent bundle without restarting the API.

## 0.12.3 (2026-12-05) {#v0-12-3}

**Added**

- Zero-downtime updates: `scripts/rolling-update.sh` starts the new API, client and admin next to the running ones and stops the old containers only once the new ones are healthy; a new container that never becomes healthy is removed and the old one keeps serving. See Operators → Upgrade → Upgrade without downtime.
- Developers: database migrations follow the expand/contract rule, so the previous release keeps working against the migrated schema during a rolling deploy.

**Changed**

- The production deploy uses the rolling update; `DEPLOY_STRATEGY=recreate` keeps the old in-place recreate for a release whose migration the previous release cannot run against.
- In `docker-compose.prod.yml` and `docker-compose.hub.yml` the API, client and admin no longer have a fixed `container_name` and check their health every 2 seconds while starting; they are still reached as `hostpanel-api`, `hostpanel-client` and `hostpanel-admin`.
- The bundled nginx and Caddy edges look the services up again and retry a refused connection instead of keeping the address they saw at startup.
- The rolling update waits `ROLLOUT_DRAIN_SECONDS` (default 10 seconds) after the new container is healthy before it stops the old one, so the proxies have time to look the service up again.

**Fixed**

- Client portal: an analytics script address that loads a tag container (a `/gtm.js` path) sends data again; the loader pushes the container start event first.
- Documentation: the Get started, Requirements, Operators guide, Customer guide, Developers, Contributing and Integrations pages had only a "Work in progress" notice; they now have real content in English, Russian and Armenian and are indexed by search engines again.
- Documentation: on tablets (768 to 1279 px wide) the top bar no longer makes the page wider than the window; its links move into the hamburger menu together with the language picker, theme toggle and social links, and the full bar is shown from 1280 px.

**Upgrade notes**

- The first rolling deploy changes the API, client and admin container names. Anything that uses `docker exec hostpanel-api` (or the client and admin names) must use `docker compose exec api` (and so on) instead.
- A release whose migration is not expand/contract must be deployed with `DEPLOY_STRATEGY=recreate`.
- If you run your own nginx in front of the stack, add `resolver` and `proxy_next_upstream` as shown on the Upgrade page (Upgrade without downtime).
- The installer still recreates the containers in place.

## 0.12.2 (2026-12-05) {#v0-12-2}

**Changed**

- Vendor-neutral defaults: storefront browser keys are `hostpanel_cart`, `hostpanel_cart_bundle` and `hostpanel_currency` (a saved cart and currency are not carried over), and `JWT_ISSUER`/`JWT_AUDIENCE` default to `hostpanel-api`/`hostpanel-clients`. Set these in `.env` to keep earlier values.
- The example environment names the database `hostpanel_dev` (`POSTGRES_DB`).
- The platform overlay joins the Docker network named by `PLATFORM_NETWORK` (default `hostpanel_network`).
- The admin documentation link examples use a neutral `docs.example.com` address.

**Fixed**

- Documentation: the notice on an older version now opens the latest docs instead of a "page does not exist" error (the docs of 0.12 and later; older versions keep the old notice).
- Documentation: the content of a step stays in one column, and wide code no longer makes the page scroll sideways (checked on all pages at 1920, 1280 and 390 px).

**Upgrade notes**

- Visitors lose a saved cart and chosen currency once after the upgrade.
- If `JWT_ISSUER` and `JWT_AUDIENCE` are not set in `.env`, everyone signs in again once; set them to the old values to avoid that.
- If you use the platform overlay, set `PLATFORM_NETWORK` to the network your services already use.

## 0.12.1 (2026-12-04) {#v0-12-1}

**Added**

- Free trials in the client portal: a plan that offers a trial has **Start free trial**, which needs no billing cycle and no payment (a guest signs in first and comes back). The portal marks a trial and its days left, and a running trial can be upgraded to paid early after a confirmation.
- Admin: service lists mark trials and filter by trial state, a dashboard card lists trials ending in the next 7 days, and a client's service page offers **Convert to paid** and **End trial**.
- Admin: the product form takes trial reminder days one at a time, shown as chips with a summary of the days the emails go out.

**Changed**

- The guest catalogue of the portal is cached in Redis and shared by every copy of the portal. The cache version rises after a committed change to a product, price, group, specification line or currency, so a change saved in the admin panel shows on the next page a guest opens instead of up to an hour later. Without Redis the cache stays in the process as before.

**Fixed**

- Client portal: a signed-in client who opened the products list, a product page, a configure page or the classic home page directly no longer lost the products once the page became interactive ("Product not found").
- Client portal: on a phone a long button label (for example an Armenian or Russian call to action on the legal pages) wraps instead of widening the page, and a long word in a heading breaks.
- Client portal: `/client` (and its language twins) opens the dashboard instead of answering 404; a visitor with no session is sent to sign in first.
- Client portal: a background sign-on check that finds no session returns the visitor to the page as asked for, so a public page no longer gains `?signin=required` or shows the "not signed in" notice. An interactive sign-in that ends without a session still shows it.
- Client portal: error pages carry the active page language, so a `/ru/` or `/hy/` 404 is no longer announced as English.
- Client portal: the footer's **About us** link is shown only when an About text is set.
- Client portal: sign-on passes the visitor's language to the identity provider (`ui_locales`), so the sign-in pages open in Russian or Armenian too, and the client-area guard sends the requested page as `returnTo`.
- Admin: the first-load session check gives each attempt 6 seconds and retries up to three times, and the loading screen says the server is slow and offers **Reload** after 5 seconds, instead of an unexplained spinner on a poor connection.
- Admin: plugin categories declared with the integration group names ("Payment Gateways", "Domain Registrars" and the rest) are translated on the plugin pages; the **Favicon** label is translated in Russian, Armenian and Spanish, and the chat **Website token** label in Armenian.

## 0.12.0 (2026-12-04) {#v0-12-0}

**Upgrade notes**

- Analytics: a saved Google Tag Manager id is migrated to its `gtm.js` script address (`https://www.googletagmanager.com/gtm.js?id=<id>`), loaded without the `dataLayer` bootstrap snippet. Tags that use the All Pages (or any page view) trigger no longer fire until you serve a self-contained script that initialises `dataLayer` itself and set its address as the analytics script (`portal.analytics.script_url`, `NUXT_PUBLIC_PORTAL_ANALYTICS_SCRIPT_URL`).
- The edge CSP no longer allows any analytics host by default. Before upgrading, add the origin the analytics script is served from, and every origin it loads from or sends data to, to `EDGE_CLIENT_CSP_SOURCES`, or the browser blocks the script.
- The built-in cPanel/WHM provider is removed. Install and switch on the `cpanel` plugin (`innovayse/hostpanel-cpanel`) before upgrading a deployment with cPanel servers; until then those servers answer `PANEL_PLUGIN_UNAVAILABLE`. The upgrade renames stored `CPanel` servers to the plugin's module `cpanel`, switches the plugin on where such servers exist and moves the old settings to the plugin (a value already saved for the plugin wins).
- The built-in MaxMind minFraud integration is removed. Install the `maxmind-minfraud` plugin; the upgrade moves the saved account id, licence key and switch to its settings.
- Shipped Caddy and nginx edges now route `/api/portal/*` to the client portal server instead of the API; custom edge configurations need the same rule for external sign-in to work.

**Added**

- Free trials run on a daily job (06:00 UTC, `ScheduledJobs__ProcessTrialsHour`): it sends reminders on the product's reminder days, and at the end converts a trial with auto-convert into a renewal invoice due after the grace days or terminates a trial without it. A trial still unpaid after the grace, or cancelled at the end of the period, is terminated. Three trial email templates are added in English, Russian, Armenian, German and Spanish (French clients get the English text).
- A client can upgrade a trial early, which ends it at once, starts the first paid period now and raises the invoice. Staff can convert or terminate a trial. While a trial runs or awaits payment, its next due date cannot be changed in the billing terms.
- A plugin badge can take its colour from the plugin's own reply: a `stat` block's `toneWhen` lists 1 to 20 rules and the first one that holds sets the tone (SDK 3.20.0). A malformed `toneWhen` is refused at install with `PLUGIN_VIEW_CONDITION_INVALID`. The SDK submodule moves to 3.20.2.
- Installing a plugin whose per-server settings are declared wrongly is refused with a clear reason (`PLUGIN_MANIFEST_SERVER_SETTINGS_NOT_ALLOWED`, `PLUGIN_MANIFEST_SERVER_SETTING_KEY_INVALID`).
- Licence products: the new **Licence** product type resells a software licence through any licence plugin, bound to the IP address or host name of the client's server. The order form asks for the address and validates it. The licence is bought when the order is paid and never twice after a lost answer; unfinished purchases are retried. Suspend, unsuspend and terminate go to the vendor, and staff and the owning client can read the licence and move it to another address (clients are limited to 5 moves an hour).
- Certificate products: the **TLS certificate** product type sells certificates through any certificate plugin, with no authority-specific code. The product form asks staff for the **Certificate server** (the authority account the product orders on), then the authority product from its live list. A paid service waits for the client's CSR, which is checked before anything is ordered; a CSR signed with SHA-1 or weaker is refused with `CERTIFICATE_CSR_SIGNATURE_WEAK`.
- Certificates renew automatically when the renewal invoice is paid. If the stored CSR no longer passes the checks or the authority refuses, the certificate waits for a new CSR while the issued one stays downloadable. The client sees a translated sentence for each refusal an issuer can leave on an order.
- Certificates: whether terminating a service revokes its issued certificate is an admin setting (**System Settings, General, Certificates**: server default, revoke or keep; every change is audited). An order not issued yet is always cancelled.
- Certificates: the order form asks for the contact person's given and family name and an optional department. **DNS TXT** validation is supported, and the client sees the record's name and value as a validation step. With e-mail validation the client may give an approver per additional name (`CERTIFICATE_DCV_APPROVER_INVALID` if one is not at that name or a parent). Revoke is offered only for a plugin that declares `certificateRevoke`.
- Provisioning panel plugins: a plugin that declares `provisioningPanelAccountRules` is asked whether it accepts an account username and primary domain when staff save them, so a name the panel would refuse fails at save time (`PANEL_USERNAME_INVALID`, `PANEL_DOMAIN_INVALID`). A connection test whose plugin answers that no credential is saved shows `SERVER_CONNECTION_NO_API_KEY` again.
- Reseller accounts: a product can be provisioned as a reseller account. The product form shows **Provision as reseller** only when every server of the product's server group is on a panel whose plugin supports it; otherwise the API refuses it with `PRODUCT_RESELLER_NOT_SUPPORTED`. A reseller is never quietly created as an ordinary account.
- Per-server plugin settings: a plugin declares the fields an operator fills in per server (for example a port), and the server form shows them in the admin language. Values are stored encrypted, a secret is shown only as set, and a blank keeps a stored value.
- Notification channel plugins: a channel plugin receives the business events staff choose on **Settings, Notification channels** (new order, paid and overdue invoice, new ticket, ticket reply, suspended service, failed domain registration, contact form message), each with a short text in the channel's language and a link into the admin panel. Delivery goes through an outbox with retries and back-off (up to 6 attempts), an event is never sent twice, and a failing channel never blocks the operation that raised it. Staff can send a test message per channel. The contact form's chat announcement uses the same outbox.
- Accounting sync plugins: an enabled plugin with the `accountingSync` capability hears about every billing document change (invoice issued, updated, paid or cancelled; payment, reversal or refund; credit note issued or voided) through an outbox delivered at least once and in order per document. The event carries the document and the client's billing identity only, and the plugin can read issued invoices and credit notes page by page.
- External sign-in: a sign-in plugin lets people sign in with its identity provider, with no provider-specific code. The client login page shows a button per enabled provider, and the profile page lists linked sign-ins with Link and Unlink (the last way to sign in cannot be unlinked). An identity signs in only once linked (the second factor still applies); linking by matching e-mail needs a verified e-mail and `auth.external_sign_in_email_link`, and new accounts need `auth.external_sign_in_registration` (both off by default, changes audited). The redirect URI to register is `<ClientBaseUrl>/api/portal/auth/external/{provider}/callback`.
- Phone numbers are validated and stored in E.164. The client, contact, checkout and domain contact forms accept a number written internationally or nationally for the country of the address and store it as `+` and digits; anything else is refused with `PhoneNumberInvalid`. Registrar plugins also receive the number split into country calling code and national number. A data migration strips the formatting from stored international numbers, and an existing number that does not parse is kept while it is sent back unchanged, so the rest of a profile still saves.
- Billing: a payment gateway can charge an invoice in another currency the panel offers when it cannot charge the invoice currency, once the operator allows it on **Currencies, Currency conversion at payment**. The method list shows the currency and indicative rate, the quote is locked with the session, and the payment is recorded in the invoice currency at the locked rate, so a short payment or one in another currency never settles the invoice. A conversion is refused when a rate is older than `billing.gateway.currency_conversion_max_rate_age_hours` (default 48). Refunds of a converted payment are sent in the charge currency in proportion to the quote.
- Virtual servers: a product can say where its servers are created. When the platform lists its locations, the product form adds **Locations**: none ticked leaves it to the platform, one fixes it and several let the client choose when ordering. The order is refused with `PRODUCT_LOCATION_INVALID` for a location outside the allowed set. Nothing changes for existing products.
- Virtual servers: a server can be reached only with an SSH key, and a platform can require one. The storefront asks for an ED25519 public key when the platform requires it (`PRODUCT_SSH_KEY_REQUIRED`, `PRODUCT_SSH_KEY_INVALID` otherwise). For an SSH-key-only server no password is stored, the portal and the admin show "SSH key access only", and the root password reset is not offered. A console given as an endpoint is shown in the portal with the password masked until revealed.
- Virtual servers: staff get **Force power off** on an Active service when the plugin supports it, and a client gets it only when the product also allows it (**Client may force power off**, off for existing products). A plugin that supports scheduled terminate terminates the service and the date the platform removes the server is stored. The product form's plan list shows a plan's display name when the plugin gives one.
- A rebuild sends the service's SSH public key again, and a rebuild on a platform that requires a key is refused before anything is erased when the service has none. A rebuild or root password reset that answers with no root password marks the server as SSH-key-only.

**Changed**

- Admin invoice page: the link of a pending gateway refund that the client must claim shows the host it opens, so staff see where it leads before following it.
- Analytics is vendor-neutral: the Google Tag Manager id setting is replaced by an analytics script address (`portal.analytics.script_url`, `NUXT_PUBLIC_PORTAL_ANALYTICS_SCRIPT_URL`, `https://` only) that loads after the visitor accepts all cookies, and a migration converts a saved GTM id. The edge CSP no longer names Google or Yandex hosts.
- The shipped Caddy and nginx edges route `/api/portal/*` to the client portal server instead of the API.

**Removed**

- The built-in cPanel/WHM provider: cPanel is now the installable plugin `cpanel`. The `Provisioning__CPanelWhmPort` and `Provisioning__CPanelUserPort` settings and the `CPANEL_USERNAME_INVALID` and `CPANEL_DOMAIN_INVALID` codes are gone; the plugin's `whm_port` and `cpanel_port` settings replace the ports.
- The built-in MaxMind minFraud integration: fraud scoring by MaxMind is the `maxmind-minfraud` plugin.
- The disk usage failure reason `MissingCredentials`, which nothing reported any more.

**Fixed**

- Certificates: every alternative name of a pasted CSR is read and ordered, not only the common name; the signature is still verified, and a CSR with malformed names is refused with `CERTIFICATE_CSR_INVALID` instead of failing the request.
- The client data export lists notification consents in a fixed order (phone, then e-mail).
- Billing: reading a gateway order no longer takes another payment on the invoice (a manual payment or credit) for the gateway session's own; the invoice now records which payment its gateway session settled.
- When a service's termination loses a concurrency conflict after the panel has already removed the hosting account, the termination is applied again, so the service no longer stays Active over a deleted account.

## 0.11.1 (2026-12-03) {#v0-11-1}

**Fixed**

- Plugins: the server also trusts the official key `official-innovayse-2026c`, which signs the Innovayse plugins released since November 2026, so updating an official plugin from the registry no longer fails with "signed with a key that this server does not trust".
- Plugins: the earlier key `official-innovayse-2026` stays trusted for plugins that are already installed.

## 0.11.0 (2026-12-03) {#v0-11-0}

**Upgrade notes**

- Database migrations run on start: virtual server images on products (`ProductVirtualServerImages`), `TrialDays` on services, tax and currency columns, `OidcSessions` and the removal of the old portal apps settings. Existing products keep no image and no rebuild restriction.
- The new `Limits` section (`Limits__MaxClients`, `Limits__MaxProducts`; `LIMITS_MAX_CLIENTS` and `LIMITS_MAX_PRODUCTS` in `docker/.env.example`) is empty by default, which means unlimited. Zero or a negative number refuses startup.
- Single sign-on now uses a built-in generic OpenID Connect client (any provider, such as Keycloak, Auth0 or Entra ID) with the same routes and configuration keys; the private sign-on package, its NuGet feed and build flag are gone.
- On a plain Linux server with agent 1.9.0, `ensure-website` refuses a server whose `/tmp` is not sticky; run `install.sh --check` to see the line to add. A server that already has an `agent.conf` keeps its settings.
- A free trial now needs a verified email address, and `billing.tax.prices_include_tax` is off by default, so existing prices behave as before.

**Added**

- Virtual servers: plugins for virtual server platforms (`virtualServer`) now create, suspend, unsuspend, terminate and change the package of a server for orders, and **Test connection** runs the plugin's own check. A module that a hosting panel plugin also serves stays with the panel, and an unsupported operation answers `PANEL_OPERATION_NOT_SUPPORTED`.
- Client portal: a client starts, stops, reboots and rebuilds their virtual server, sets a new root password and opens its console from the service page. The root password is shown once and never stored, logged or audited; a console address is accepted only when it is a short-lived `https` link.
- Client portal: virtual server actions work only on the client's own active service, need View Products & Services (reads) or View & Modify Product Passwords (actions), and share the new `virtual-server` rate limit (`RateLimit__VirtualServer__*`, 30 per 60 seconds).
- Admin: on a product whose server group holds a virtual server platform server, **Package Name** becomes a **Plan** list, with an **Image** list and **Images a client may rebuild from**, read from the platform; a client's rebuild is narrowed to those images.
- Admin: **Platform servers** on a plugin server's row actions lists the platform's servers and marks each as linked to a service, not linked, or a live service the platform does not hold; it only reads.
- Operators can cap how many clients and products one installation holds (`Limits__MaxClients`, `Limits__MaxProducts`). Creating one more answers 409 `INSTANCE_CLIENT_LIMIT_REACHED` or `INSTANCE_PRODUCT_LIMIT_REACHED` in every language, whether it comes from an admin, a registration, a first order or an import (the record is skipped with `InstanceLimitReached`).
- Instance limits count every row, including closed clients and hidden products, and creates are serialised so two requests cannot both take the last place. Lowering a cap below today's count only blocks new rows, and the demo and development seeders are not limited.
- Plugins can read product names through the host API (SDK 3.18.0, `GetProductsAsync`, up to 50 products): admin calls read every product, client calls only offered products or the client's own, so a hidden product never reaches a client page.
- Plugins: the `submit` of a form block in a plugin view takes an optional `confirm` text that asks the question before the form is sent; an older host ignores it.
- Billing: tax rules gain a default rule (no country and no region), a tax type (VAT, GST, sales tax or other, only a label) and an audience (everyone, individuals or businesses); the rule written for the client's kind wins over the one for everyone.
- Admin: the tax rule create and edit forms are full pages, and the create form asks for a country or the explicit **Default rule** choice.
- Billing: the `billing.tax.prices_include_tax` setting says the listed prices already contain tax. A new invoice then shows each line's price before tax with the tax separately, each line carries its own tax rate and amount adding up to the invoice's tax, and a client who owes no tax pays the listed price. The switches are in the Tax settings card of the admin tax rules page.
- Billing: a currency rate set by hand is pinned. The daily update and **Update Exchange Rates** skip it and list it as kept as set by hand; the **Release manual rate** row action (`POST /api/admin/currencies/{code}/release-manual-rate`) lets the next update overwrite it, and making a currency the base clears its pin.
- Admin: a currency stores and shows when its rate last changed.
- Client portal: a client chooses their billing currency in the profile when more than one currency is enabled; the change is refused with `CLIENT_CURRENCY_ALREADY_INVOICED` or `CLIENT_CURRENCY_LOCKED_BY_CREDIT` under the same rules as for staff.
- Sign-on: built-in generic OpenID Connect sign-on (code with PKCE, discovery from `Sso:Authority`, server-side sessions), with configurable scopes and roles claim; roles still come from `SubjectRoles`.
- Client portal: a signed-in `?authuser=` that names another account restarts sign-on with a login hint.

**Changed**

- Admin: the sidebar section that lists pages installed plugins add is now called **Apps** instead of *Add-ons*, which read like the catalogue's service add-ons.
- Admin: the account menu at the foot of the sidebar holds only Settings and Sign out, because the language and theme entries repeated the top bar; the whole account card opens it and is announced with the account name and role.
- Admin: the plugin install window names its check step **Check the package** instead of **Verify signature**, because the step also refuses a bad manifest, view document or version rule.
- Reports: the currency filter of the revenue and annual income reports now means the invoice currency; only invoices issued in that currency are counted, and amounts stay in the base currency. It offers the enabled currencies and **All currencies**, and the income forecast has no currency filter.
- Hosting: accounts on a plain Linux server are isolated from each other (agent 1.9.0): each gets a private `tmp` and `.php-sessions` folder, the php-fpm pool is confined to the home with `open_basedir`, process-running functions such as `exec` and `shell_exec` are disabled, and an account SSH login lands in its jail.
- Hosting: `install.sh --check` warns when `/tmp` is not sticky and when `/proc` is mounted without `hidepid=2`.
- Trials: the days of a free trial count from the activation of the service, not from the order; a hosting trial the client has not set up yet has no end date.
- Trials: a free trial is given only to a verified email address, and `POST /api/me/services/trial` answers `403` with `TRIAL_EMAIL_NOT_VERIFIED` otherwise.
- The edge policy of the client portal and the demos allows the Yandex Metrika tag (`https://mc.yandex.ru`, `https://mc.yandex.com`) in both the Caddy and the nginx edge.

**Removed**

- Client portal: the header widget relay, the portal API proxies, the app launcher and the account-switch and profile routes that only served the old private sign-on widget.

**Fixed**

- Plugins: a plugin setting's manifest `default` is now used. The plugin reads it until the admin saves a value, it satisfies a required setting, and the admin form shows it; a secret's default is never sent to the panel.
- Client portal: the phone menu takes focus when it opens and keeps it, and Tab from outside an open drawer or dialog moves into it.
- Admin: a failed plugin install, update, removal or upload says it failed in the heading and hides the empty progress bar; the window is wider.
- Client portal: a bundle's order page shows its configurator again, and each bundle component picks its billing cycle inside its own row.
- Client portal: sidebar links and the links a plugin page opens keep the reader's language, so a reader in Russian or Armenian is no longer switched to English.
- Client portal: product cards of the classic storefront show their cover art again when a product has no image.
- Sign-on: signing out of single sign-on returns to the sign-in page in the visitor's language.

## 0.10.4 (2026-11-29) {#v0-10-4}

**Upgrade notes**

- The server API address check now refuses a host whose last label is numeric or a hex number, such as `127.1` or `0x7f.1`. An existing server with such an address fails validation the next time it is saved.

**Changed**

- Admin: every list uses one shared table shape, with its own header and empty state, and rows no longer style their own borders.
- Client portal: colours come from theme tokens that mirror the admin vocabulary, so light and dark themes no longer need a dark variant on every colour.
- Hosting panels: a cancelled request is passed on as a cancellation instead of being reported as an upstream failure.
- Admin: a plugin that fails to load shows a fixed message in the plugin list, and the cause is written to the server log.

**Fixed**

- Servers: the list shows a readable label for a provisioning module the host does not know.
- Docs and project pages: the Discord invite links in the README, the contributing guide, the support page, the issue templates and the docs point to the new permanent invite.

## 0.10.3 (2026-11-29) {#v0-10-3}

**Added**

- `GET /api/payment-method-names` names every gateway id stored on an invoice or a payment and every installed payment plugin, for any signed-in caller; the client portal reads it through `GET /api/portal/client/payment-method-names`.

**Changed**

- A payment taken through a gateway plugin that is not installed is named readably everywhere: the installed plugin's display name, then the plugin registry's name for that id, then the id made readable (`example_gateway` reads Example Gateway). This covers the admin invoice, transaction and order lists and details, the refund tab, the client invoice, service, domain and profile pages and the invoice PDF.
- Admin reports print no fixed dollar sign any more: the direct debit report writes each amount with its invoice's currency code, and a report table that names no currency prints the plain grouped figure.

**Fixed**

- Client portal: signing out in local mode sends the visitor to the sign-in page in the language they were reading.

## 0.10.2 (2026-11-28) {#v0-10-2}

**Added**

- Billing: the invoice PDF names its payment method in the client's language. A built-in method is translated, a payment taken through a gateway plugin is named by the plugin's display name, and any other method is printed as stored.

**Changed**

- Admin: every amount written with its currency has one shape, such as 9,000.00 AMD, in the lists, invoice details, dashboard tiles and recent invoices, reports that carry a row currency and the activity feed.
- Admin: the invoice and transaction lists name a payment taken through a gateway plugin by the installed plugin's display name instead of its stored id.

**Fixed**

- Printing an invoice or a credit note works again in the admin panel and the client portal; the shipped edge policies now allow the `blob:` frames the hidden print frame uses.
- Client portal: credit notes, credit and account pages show the "no client profile" notice for a signed-in user without a client record, like the other customer pages, instead of sending requests the API refuses.
- Client portal: redirects keep the language prefix, including the emails, profile and users entry pages, the sign-in and dashboard redirects of the client area, registration and invitation sign-in links, service setup redirects and the dashboard domain search.

## 0.10.1 (2026-11-28) {#v0-10-1}

**Upgrade notes**

- Breaking: the admin base path option is removed. The admin is always served at the root of its own host, `ADMIN_BASE_URL_PATH` is no longer read and the hub compose file no longer requires it. Remove it from `docker/.env`; if the admin was served under a path of the portal host, move it to its own host with `ADMIN_DOMAIN` and `ADMIN_BASE_URL` before updating.
- A new database table `ActivityReads` stores notification read marks and is created by the migration.
- New compose variables `PLUGIN_DRAIN_SECONDS`, `PLUGIN_RESTART_DELAY_SECONDS` and `API_STOP_GRACE_PERIOD` (default 45s). The API service of the compose file needs a restart policy that survives a clean exit (such as `unless-stopped`), because plugin changes can restart the host; `install.sh --check` now fails without one.

**Added**

- Billing: the invoice and credit note PDF have a new layout with a status pill, seller and client side by side, an amount due headline with a pay link, bank transfer details on unpaid invoices and a footer on every page, in the client's language.
- Storefront settings have a **Company** group with the legal company name, tax ID and registration number, which the documents print.
- Client portal: the invoice page has a **Print** action that prints the same PDF as the download, and the admin Print now prints that PDF. Invoice and credit note lists use a row actions menu (View, Download PDF, Print, Pay), and every client list row opens on click or Enter.
- Admin: a plugin install, update, removal or restart shows its real progress in one dialog with the plugin's logo, steps, a download progress bar, elapsed time and the outcome.
- Plugins: changes apply automatically with no manual restart. The host first reloads the plugin in place and restarts itself only when that is not possible; several changes made within `Plugins__RestartDelaySeconds` (default 3) share one restart.
- Plugins: before a restart `GET /health` answers 503 `HOST_DRAINING` so proxies stop sending traffic, running requests and jobs finish within `Plugins__DrainSeconds` (default 30), and the container restarts.
- Plugins: a new version that fails to load never takes the host down. The previous version is restored, the change is recorded as Failed with the reason and is not retried. The plugin manager shows Staged, Restarting, Loaded and running, and Failed.
- Admin: the activity log records plugin changes applied in place or by restart, failed and restored changes, and manual restarts, with who, old and new version and result.
- Admin: a **Restart now** action in the plugin manager applies staged changes that were not applied, with a blocking Restarting window until the host is back.
- Admin: plugin widgets draw their body from the plugin's view, and an admin plugin call that names a service runs for the client that owns it.
- Admin: staff can turn auto renew at the registrar on or off on its own, apart from the panel's renewal of the domain; `POST /api/domains/register` accepts `registrarAutoRenew`.
- Admin: staff can import domains a registrar already holds into a client, with the real expiry and status, without an order, invoice or charge.
- Admin: the domain product can be created in the product form (type **Domain**, price from the extension table).
- Admin: the **Change package** dialog offers the packages of the server's panel in a select when the panel plugin can list them; otherwise the field stays free text.
- Admin: a failed server connection test says why, with an error code, and distinguishes a timeout from a failed secure handshake.
- Admin and client portal: **Open panel** shows the icon of the plugin that serves the panel and, for a panel that cannot sign anybody in, a dialog with the login details (user name, domain, server address, sign-in link; never a password).
- Plugins: the host accepts a panel sign-in link only if it is an https address without user info on the server's own host.
- Totals of invoice, quote and credit note tables line up with the Amount column in every editor, and on a phone each line shows its caption at the start and its figure at the end.
- Plugin developers: guidance on writing a plugin that can be unloaded, and the new options in the operator documentation in English, Russian and Armenian.

**Changed**

- Admin: adding an existing hosting account checks that the account is on the chosen server, refuses a missing account, and asks for confirmation when the panel cannot read accounts or when another service already uses the domain. The panel's address is stored as the assigned IP.
- Admin and client portal: **Open panel** is generic for every panel and goes only through the plugin that serves the server; on refusal the portal shows the API's message instead of guessing a sign-in page. The old `cpanel-sso` routes are replaced by `panel-sso`.
- Client portal: on a phone the page header keeps its main action as a labelled button and folds the others into a menu, tabs scroll without a scrollbar and selects fit the screen.
- Storefront inputs and buttons of the search bars, home domain card, newsletter and knowledge base search have the same height, and domain results load with a skeleton.
- Admin: the notifications drawer is redesigned with typed icons, titles in the interface language, client and amount, unread dots, an unread counter, **Mark all as read**, an All or Unread switch and grouping into Upcoming, Today and Earlier. The feed now also lists payments received and tickets waiting for staff.
- Admin: notification read marks are stored per admin on the server and follow the admin to any browser.
- Admin: number inputs keep a width that fits the value, the invoice editor sizes its quantity and price columns to content, and Save and Cancel sit in the items card.
- Documentation and the README match the current code again, in English, Russian and Armenian.
- Development images carry their own tags, and the pipeline fails when a production image would start the development server.

**Fixed**

- Error and validation messages say what happened, why and what to do next, in English, Russian, Armenian, French, Spanish and German. A refused service status change names the reason, and the service page offers only the allowed statuses.
- Admin: list searches match part of the text in any letter case, including client name, company and sign-in email, on invoices, quotes, transactions, orders, domains, services, tickets and cancellation requests.
- Client portal: the header widget no longer fails on `/widget/account-elements.js`.
- A malformed `Authorization: Bearer` token is answered with 401 instead of 500.
- A request refused by authorization is answered once and no longer logs the "Response already started" warning.
- Client portal: the service switcher always names the open service, and the Assigned IP field hints with a documentation-range address.
- Admin: registering a domain no longer switches on registrar auto renew together with the panel renewal.
- Client portal: the domain search rejects a malformed name in the browser without sending a request.
- Client portal: browser-only pages (client area, cart, checkout) show a loading state while the app starts, and a signed-in person with no client record no longer triggers refused plugin and credit requests.
- A request cancelled by the browser (reload or navigation) is no longer logged as a server error.
- Admin: the permissions list of a plugin shows a label for every capability in every language instead of a raw key.
- Admin: the connection status of a panel plugin reflects its servers, and shows "Partially online" when some are online and some offline.
- Admin: a server connection test with an unknown account count no longer says "0 accounts", and a missing version leaves no stray separator.
- Admin: the Change package dialog asks to choose the package when a list is shown and to type the name only when the panel cannot list.
- Admin: plugin icons on the plugins list carry the plugin's name as alt text.
- Admin: invoice, client, domain, transaction and contact type statuses and the report status words show in the interface language.
- Billing: bank transfer and card payments are stored as Bank Transfer and Card and show translated labels in invoice and transaction lists, also for imported bank transfers.
- Admin: production-check fixes: plugin card tags fit, relative times and month names have fallbacks in every language, the services list has a create action and an actions column, the invoice number opens the invoice, and an invoice records the gateway of its first payment as its payment method.
- Admin: the plugin card wraps its footer and tag rows, and the text of a text link starts at the left.
- The SSO sign-out sends the bare origin as its return address.
- Client portal: adding a domain to the cart shows an error instead of failing silently, every domain input checks the name with one rule, and plugin icons update at once after a plugin update.
- The French registrar validation text no longer names registrars that are not installed plugins.
- The volume init step and the mail catcher stay among the API's compose dependencies.
- The SSH key agent unit tests run as an unprivileged user on every CI runner.

## 0.10.0 (2026-11-24) {#v0-10-0}

**Upgrade notes**

- Breaking: built-in Control Web Panel (CWP) support is removed together with the `cwp` integration, the `GET /api/admin/integrations/cwp/server-info` endpoint, the `HttpResilience:Cwp` profile and the built-in `Centos` server module. Install and switch on the CWP plugin before upgrading a deployment with CWP servers; until then those servers answer `PANEL_PLUGIN_UNAVAILABLE`.
- The SSH key agent no longer carries a hosting panel profile; the profile and helpers come from the panel plugin.
- A migration (`AddServiceWebsitePhpCliPath`) adds a PHP CLI path to websites; existing rows stay empty.
- SSH key agent: enrolment with no `jail_sections` is refused, and on RHEL or AlmaLinux with SELinux enforcing `ensure-website` is refused until SELinux is permissive.

**Added**

- Client portal: available in French; the language switcher shows the French flag, clients can choose French in their profile, and search engines get French alternates. Legal texts, e-mails and credit note PDFs stay in English for now.
- Admin: available in Spanish, with every screen, label and message translated.
- Client portal: a client can start a free trial of a product that has one, without an order or an invoice. One trial per product; a trial service is left out of renewal invoicing, reminders and overdue suspension.
- Admin: **Sync with panel** on a service's Module commands card reads the account from the panel and aligns suspension, package and optionally the password with the platform, and records the panel's IP address, now labelled **Assigned IP**.
- Plugins: a hosting panel plugin can declare `provisioningPanelAccount` (SDK 3.15.0) for panel account reads, and `sshAgentProfile` to ship its own SSH key agent profile, so a new panel needs no host change.
- Admin: the Settings tab of a hosting panel plugin lists the servers it serves, with connection status and last test time, and a link to the Servers page.
- Admin: a plain Linux server with no control panel is a server module of its own (**Linux server (no control panel)**), served by the built-in `generic-linux` SSH agent profile, with SSH accounts, websites and databases.
- SSH key agent 1.6.0: website and PHP helpers for plain Linux servers with Apache or nginx and PHP-FPM, and `ping` reports the PHP CLI path of each version.
- Plugins: a website a plugin set up reports its PHP CLI path (`PluginWebsite.PhpCliPath`, SDK 3.16.0).
- SSH key agent 1.6.0: database helpers for MySQL or MariaDB on plain Linux servers, with at most 10 databases per account and a password shown only once.
- SSH key agent 1.7.0: a jailed SSH account can deploy a site, because the jail gets the common deploy tools, PHP binaries and the CA bundle; `install.sh --check` names jail sections missing from `/etc/jailkit/jk_init.ini`.
- SSH key agent 1.8.0: an SSH key can be limited to the addresses it may be used from, and the server host key is reported; clients see the allowed sources next to their key. A plugin can issue such a key with SDK 3.16.0.

**Changed**

- The host no longer special-cases the plugin SDK's former package name `Innovayse.SDK`; only `Hostpanel.Sdk` is reserved.
- SSH key agent: jail sections and extras are set by the profile instead of being built into the agent.

**Removed**

- Built-in Control Web Panel support; the CWP plugin replaces it.
- The hosting panel profile and helpers in the SSH key agent, and the `Cwp7` module id.

## 0.9.1 (2026-11-23) {#v0-9-1}

**Added**

- Admin: a server can carry its own **API address** for panels reachable only over a VPN or a private network. HostPanel dials it for cPanel/WHM and panel plugin calls, while the host name still builds the links shown to clients. Left empty, nothing changes.

**Changed**

- The connection test and the disk usage report dial a server's API address too, and panel plugins get the same address.
- An API address must be a host name or an IP address with no scheme, path, port or spaces, up to 253 characters; link-local and cloud metadata addresses are refused.

## 0.9.0 (2026-11-22) {#v0-9-0}

**Upgrade notes**

- Install and switch on the Plesk and Control Web Panel 7 plugins before upgrading a deployment that has servers of those types; until then those servers answer `PANEL_PLUGIN_UNAVAILABLE`. cPanel stays built in.
- Registrars are plugins now. Install and switch on your registrar plugins before upgrading. The `NameAm` and `Namecheap` configuration sections no longer have any effect, and their admin settings (`integration:nameam:*`, `integration:namecheap:*`) are not carried over, so enter them again in the plugins' own settings.
- Plugin registries must send `sdkPackageVersion` (a strict `major.minor.patch`) instead of `sdkVersion`.
- A new invoice column `GatewayReversalNotifiedAt` and the settings `RateLimit__PluginOrderRead__PermitLimit` (6) and `RateLimit__PluginOrderRead__WindowSeconds` (60) are added.

**Added**

- Plugins: a package records the SDK it was built on (`sdkPackageVersion`). Uploading or installing a plugin built on a newer SDK than the server ships is refused with `PLUGIN_SDK_NEWER_THAN_HOST`, and a plugin that cannot be loaded shows as refused, with its error, in the plugin list.
- Plugins: hosting panel plugins are now called. A server whose control panel type a plugin serves gets account creation, suspension, unsuspension, termination, package and password changes, the panel sign-in link, disk usage, Test Connection and the periodic account count sync through that plugin, and the host never falls back to another provider.
- Plugins: a panel's refusal (unknown package, rejected user name or password, limit reached, credentials refused) reaches the administrator or client as a sentence in English, Russian, Armenian, German and Spanish. A panel that finishes an account later keeps the service pending until the retry activates it.
- Plugins: registrar plugins now register, transfer, renew and manage domains, including availability, nameservers, contacts, lock, privacy, authorization code, DNS records, email forwarding, WHOIS and TLD price sync. A registrar's refusal reaches the client as a sentence in their language, and the screens hide the actions a registrar does not offer.
- Plugins: Test Connection works for registrar plugins, and the availability check reports a name under an extension no registrar sells as not available.
- Admin: servers have a new setting, "Trust the self signed certificate of this server" (off by default), so a plugin can accept that one server's self signed certificate.
- Admin: the server form and the module filter of the server list list every control panel type, including those of installed plugins, so a plugin's panel can be picked as soon as the plugin is installed.
- Plugins: a plugin that declares the `serviceConnection` access can read the server connection of one of the calling client's own services, only when an administrator bound the product to one of its widgets. Every read is written to the client's activity log.
- Plugins: payment, registrar and provisioning plugins can add client and admin pages, menus and service tabs, like app plugins.
- Plugins: a payment plugin's callback can ask the host to read a gateway order, and the host settles only from the plugin's answer. Staff get one email per payment session when a gateway later reports a settled payment as no longer paid.
- Plugins: a callback can answer with a redirect to a path on the panel or to an allowed `https` address.
- Plugins: the host accepts the capabilities of the SDK 3.11.0 for registrar, hosting panel and virtual server plugins, and refuses invalid `serverModules` or `connectionRole` settings with clear codes.
- Plugins: panel, virtual server and registrar plugins reach their servers through a safe host transport that refuses loopback, link-local and metadata addresses and follows no redirects.

**Changed**

- Plugin registries: the SDK version of a release is named `sdkPackageVersion`, and the admin panel shows it in the install dialog, the installed overview and the version list.
- Hosted gateway refunds carry the transaction id the plugin reported when the payment became paid.
- A server's control panel type is a text id chosen from the built-in panels and installed plugins, compared ignoring case. Existing servers and services keep working unchanged.
- Domains and TLDs name their registrar by plugin id, and the admin registrar picker lists the installed registrar plugins. A TLD with no registrar configured no longer falls back to one.

**Removed**

- The built-in Plesk and Control Web Panel 7 providers, their `Provisioning:PleskPort`, `Provisioning:Cwp7ApiPort` and `Provisioning:Cwp7UserPanelPort` settings and the `HttpResilience:Plesk` and `HttpResilience:Cwp7` profiles. The Plesk and Control Web Panel 7 plugins replace them.
- The built-in registrar providers, their configuration sections and the registrar placeholders on the Integrations page, which now lists registrars from their plugin manifests.

**Fixed**

- The plugin preview frame reloads with a revision, so it never shows a cached page.

**Security**

- SSH key agent: `jail_extras` can no longer copy private key material (`private` directories, `*.key`, `ssh_host_*_key`, `privkey*.pem`, `*.p12`, `*.pfx`, `*.jks`) into customer jails. Enrolment fails, and `install.sh --check` warns and prints safe trust paths.

## 0.8.0 (2026-11-21) {#v0-8-0}

**Upgrade notes**

- Database migrations come with this release: an `ExpiresAt` column on `PluginDataEntries`, an `AllowedPaymentMethods` column on `ProductGroups`, and a wider `Settings.Value` column for legal texts.
- A plugin store scope holds at most 1000 keys, and `PluginApi:MaxStoreKeysPerScope` can lower but no longer raise that limit.

**Added**

- The admin panel is available in German, with every screen, message and label translated. Machine translations wait for a native review.
- German and Spanish as API and content languages: error and validation messages, email templates, credit note PDF labels and demo content, plus slides, FAQ, knowledge base, storefront texts and more in the admin panel.
- The client portal is available in German and in Spanish: language switcher flags, a profile language choice and alternate pages for search engines. Legal texts stay in English for now.
- Plugins: the host plugin store supports values with a time to live of up to 30 days, an atomic write-if-absent and listing keys by prefix. A periodic job (`ScheduledJobs:SweepExpiredPluginDataIntervalMinutes`, 15 minutes by default) removes expired rows.
- Plugins: a store write that would pass the key or size limit now throws the SDK's `PluginStoreQuotaException`, so plugins can handle a full store.
- Billing: a product group can be restricted to chosen payment methods in the new Product groups dialog. Checkout and invoice payment offer only the methods every group allows, and a cart whose groups share no method is refused with `PAYMENT_NO_COMMON_METHOD`.
- Admin: Settings, General has a Legal texts card where an operator writes its own terms of service, privacy, refund, acceptable use and cookie policies per language. An empty language shows the English text, and the footer now links the acceptable use policy.
- The public product catalogue returns each product's `sku`, and a SKU may take the shape `family:value`.

**Fixed**

- Billing: a paid plan upgrade of a digital service now tells fulfilment plugins about the new plan, so the customer gets the entitlements at once instead of at renewal.
- The public demo looks alive after a reset: its sample data is dated from the day of the reset, with income spread over many days and a realistic mix of paid, open and overdue invoices.
- The admin footer of the public demo shows the real release version instead of `0.0.0-dev`.
- Admin: the panel no longer opens on a blank screen while it checks who is signed in, and a failed first navigation ends in the load error.
- Billing: a payment started for an invoice tells the payment plugin the client's address and language, so gateways that require a payer email can be used.

## 0.7.2 (2026-11-20) {#v0-7-2}

**Removed**

- The special hosting preparation that ran after a service was provisioned, with its product metadata key, the SSH key agent operation, its CWP helper and its `agent.conf` setting.

## 0.7.1 (2026-11-20) {#v0-7-1}

**Changed**

- Plugin access to the websites and databases of a hosting service runs through one shared flow, with no change in behaviour.

## 0.7.0 (2026-11-19) {#v0-7-0}

**Upgrade notes**

- The VAT MOSS report is now the OSS report: use `GET /api/reports/oss`. The old `GET /api/reports/vat-moss` still answers as a deprecated alias for this release only.
- Many list endpoints now require `page` and `pageSize` (1 to 100) and refuse a missing page, an oversized page or an unknown filter value with 400. Servers, TLD pricing, email campaigns, tax rules, email logs and billing lists now answer a page object instead of a plain array.
- `POST /api/me/invoices/{id}/gateway-payment/complete` now needs a JSON body (`{}` at minimum), and `formPost.action` is removed from the payment start response (use `redirectUrl`).
- `GET /api/clients/{clientId}/billable-items` renames `invoicedPage` and `invoicedPageSize` to `page` and `pageSize`, and the plugin registry search parameter is now `search` instead of `q`.
- A database migration makes the database refuse a product option group whose quantity range has only one end set. It stops with an error if such a row exists, so fix it by hand first.
- A UK VAT check needs `HMRC_VAT_CLIENT_ID` and `HMRC_VAT_CLIENT_SECRET`. `VatCheckValidForDays` must exceed `VatRecheckAfterDays`, or startup refuses.

**Added**

- Plugins can ask for access to the websites and databases of a client's hosting service. The install confirmation lists both new kinds of access in words.
- Products store free-trial settings (offered, length, auto-convert, reminder days, grace period) in a new Free trial block. This stage only stores them; clients cannot start a trial yet.
- A product can cap how many services of it are live at once and allow one live service per client. A sold out product leaves the public catalogue, and new orders are refused with `ORDER_PRODUCT_SOLD_OUT` or `ORDER_PRODUCT_ONE_PER_CLIENT`, even under parallel orders.
- Billing: the European Central Bank can be chosen as the exchange rate source per installation on the Currencies page.
- Billing: VAT rates per EU member state under Settings, VAT Rates, with the day each applies from. The 27 standard rates ship with the application, and an invoice keeps the rate of its invoice date.
- Billing: digital services sold to consumers in another EU member state are invoiced at the client's country rate when the seller country (`billing.tax.seller_country`) is set. Products have a new Digital service flag.
- Billing: client VAT numbers are checked against VIES (EU) and HMRC (UK), and a business with a valid number in another country gets invoices without VAT that state the reverse charge. The check runs when the number is saved, on demand with Check again and daily for old verdicts, and clients can enter the number in the portal.
- Plugins: an action in a plugin view can open an address from the route's reply in a new browser tab (`openUrlFrom`, SDK 3.10.0).
- Plugins: the `agentProfile` of a panel plugin manifest must be one of the SDK's profile names, otherwise it is refused with `PLUGIN_MANIFEST_AGENT_PROFILE_INVALID`.
- Admin: the plugin manager is a card grid with a page per plugin, and the system settings page is split into tabs.
- Admin: the dashboard shows charts with real data for the last 30 or 90 days.
- Admin: on a phone, tables show as cards and the menu opens as a bottom sheet that follows the finger.
- Admin: every loading state follows the real layout of its page.

**Changed**

- Reports: the VAT MOSS report is renamed OSS (One Stop Shop), at Reports, OSS (`/reports/oss`), and the old admin address redirects to it.
- Docs: the quick start walks from install to the first provisioned service, and a new migration in fifteen minutes guide covers moving from another billing system, in English, Russian and Armenian.
- Admin: the domain list searches, filters (status, registrar) and pages on the server, and shows the registrar, period and next due date. The separate Domain Registrations page is gone.
- Admin: the support ticket, order, service, user, fraud log, fraud block list, plugin registry, TLD pricing, email campaign, tax rule, server, product, activity log, gateway log, email log, knowledge base, announcement and network issue lists search, filter and page on the server. Filters show as removable chips and stay in the address.
- Billing: the invoice, credit note, quote, transaction, billable item and cancellation request lists, and the matching tabs of a client's profile, search, filter and page on the server. Transaction totals describe the filtered rows, and the exact amount filter on billable items is gone.
- Admin: the network issue list uses a single status filter instead of the Open, Scheduled and Resolved tabs.

**Fixed**

- Admin: floating lists are opaque, so the form behind them no longer shows through.
- Admin: the Hidden switch of a product is kept as the product status.
- Admin: the dashboard domain search prefills the domains page, and a stalled lazy route load no longer hangs the panel.
- A subject role is granted in one atomic insert, so parallel first orders do not collide.
- Installing a plugin from the registry refuses a plugin the registry does not list before anything is downloaded, and stops after the first registry outage.
- Deploys: image pushes and pulls retry once after a stall, rollbacks happen only after containers were recreated, and stale git lock files are cleared before fetching.
- The database now refuses a product option group whose quantity range has only one of its minimum and maximum set.

## 0.6.0 (2026-11-16) {#v0-6-0}

**Fixed**

- Docs: the documentation app starts again on a site whose Content Security Policy has no `unsafe-eval`.
- SSH key agent 1.4.0: a new `remove-jail` operation removes the SSH jail and mount unit of an account the hosting panel has deleted, and HostPanel asks for it after terminating a service's hosting account.

## 0.5.0 (2026-11-13) {#v0-5-0}

**Upgrade notes**

- The ticket status Answered is gone; a data migration turns existing Answered tickets into Awaiting Reply.
- The HTTP clients the host hands to a plugin no longer follow redirects, as plugin SDK 3.7.0 requires. A plugin that relied on a followed redirect must handle the 3xx reply itself.
- With single sign-on, register the API as the back-channel logout receiver (`/api/auth/backchannel-logout`) for this client, and pass the provider's issuer to the API as `SSO_ISSUER` (copy `issuer` from `/.well-known/openid-configuration`, trailing slash included). Otherwise an admin session outlives a sign-out everywhere.
- Fraud detection is off until `fraud.enabled` is turned on.
- An upgrade with `install.sh` now backs up the database into `backups/` first and stops if the dump fails; the installer can roll back to that backup.

**Added**

- Payments: a payment plugin can answer a form post or a browser step (plugin SDK 3.7.0). The portal builds the form or sends the payer to the page, then hands the return parameters to the plugin before reading the payment status.
- Plugins: a public callback can answer an HTML page, so a gateway can serve its checkout page under a strict content security policy limited to the `externalOrigins` the plugin lists.
- Plugins: the admin Browse tab shows plugin cards three per row on wide screens, with the registry rating (stars, average and number of reviews).
- Plugins: restricted registry plugins are given only to an installation the registry has verified, using an Ed25519 key pair that Hostpanel generates once.
- Plugins: manage registry plugins from the admin panel. A details page shows the publisher's links, versions with release notes and permissions, and lets you install a chosen version, update, downgrade with confirmation or uninstall. A paid or private plugin has a write-only licence key card.
- Plugins: release notes are shown in the admin and before an update.
- Admin: plugin pages and an **Add-ons** menu are built from what plugins declare.
- Plugins: a modern chat block and a compact plugin view layout; a preview can offer element selection to a chat when the view declares it.
- Docs: operator and developer pages for the plugin registry and its read contract.
- Payments: a client can save the payment method within the checkout payment, with a recorded consent.
- Billing: manual bank transfer. The invoice moves to Payment Pending and shows the bank details with copy buttons and a reference, and a **Pending Bank Transfers** page under Billing lets staff confirm each transfer.
- Billing: client wallet. The client area has a **Credit** page with the balance, its history and **Add funds**; top-ups are limited by `billing.credit.topup_min` and `billing.credit.topup_max` and paid by bank transfer or an installed gateway.
- Billing: credit notes. Staff can issue a full or partial credit note against a paid invoice, with the value going to the client's credit balance or back through the gateway as one refund.
- Billing: tax rules per country and optional region, with automatic tax on new invoices. Admin gets **Settings, Tax Rules**, and the client profile has a **Tax ID** and a **Tax Exemption Reason**.
- Billing: the exchange rates refresh by themselves every day at 03:00 UTC.
- Admin: an **Upcoming Renewals** page under Billing lists services and domains renewing in 30, 60 or 90 days, with automatic renewal switches and manual renewal invoices, and a list of domain renewals left claimed for staff to release.
- Services: plan upgrade and downgrade with proration. A client opens the **Change Plan** tab of a service and sees the prorated amount of each plan; upgrades wait for payment and downgrades for staff approval. Staff get **Clients, Plan Changes**.
- Products: configurable product options (dropdown, radio, checkbox, quantity and text groups) with priced options, display order and quantity limits.
- Products: bundles of products with one primary product, an optional included domain and a percentage or fixed discount. Clients order a bundle from the new **Bundles** page of the storefront.
- Clients: client groups with a default group, a colour badge, a list column and filter, and a group discount shown on invoice lines. Guest checkout clients join the default group.
- Orders: fraud detection scores registrations and orders from 0 to 100, with block lists, an optional MaxMind minFraud check, a fraud log, and an **Under Review** queue where staff approve or reject orders.
- Orders: a failed order line can be retried; an accepted order with a failed line shows the new status Incomplete.
- Email campaigns: an admin writes a marketing email, picks segments (all active clients, owners of a product, a country, upcoming renewals, a client group or inactive clients), previews it and sends it now or later to clients who agreed to marketing email.
- Email campaigns: one click unsubscribe, a confirm step on the unsubscribe page, a send throttle, and open and click tracking with open and click rates.
- Status page: monitoring and uptime for services shown on a public status page.
- Knowledge base: articles belong to a category by id, have a slug and are written per language; deleting a category that still holds articles is refused.
- Reports: the VAT MOSS report subtracts account credit notes in the quarter they were issued.
- Domains: an admin can cancel a pending domain transfer, and the registrar's refusal is shown in plain words.
- Services: editing a hosting account's username checks it against the cPanel account rules and answers `CPANEL_USERNAME_INVALID` for a bad name.

**Changed**

- Plugins: the HTTP clients the host hands to a plugin no longer follow redirects; a 3xx reply reaches the plugin as it is.
- Installer: a rollback that is blocked by a busy database is retried and, if it stays blocked, the live database is put back with a clear message.
- Storefront: the plan toggle on the home and hosting pages offers every billing cycle the plans are priced on, and each card shows the price per month for the chosen cycle.
- Storefront: the slides feed carries `pricing.fromPrice`, the lowest monthly equivalent across all cycles.

**Removed**

- Support: the ticket status Answered and the Customer-Reply filter of the admin ticket list are removed; the old Answered filter is now named Awaiting Reply.
- Admin: the Send Email checkbox on the Open Ticket page is gone; it never did anything, as the department is always notified.

**Fixed**

- SSH key agent 1.2.3: adding a key to an already jailed account copies only the `jail_extras` entries that are missing or changed, instead of about 20 seconds of CPU per key.
- Payments: the payment method consent wording must be a version the portal published, and a consent is revoked when its payment will never store the method.
- Plugins: the shipped maintainer key now matches the key official plugins are signed with, so a fresh server installs official plugins without extra setup.
- Plugins: a plugin is no longer skipped with "Entry point type not found" because of a wrong SDK assembly version, and the log says why an entry point could not be loaded.
- Plugins: two simultaneous first writes of one plugin key no longer fail.
- Services: a plan change no longer gets stuck when its upgrade invoice is cancelled, and the upgrade invoice falls due after `Orders:InvoicePaymentTermDays`.
- Client area: only a Pending hosting service shows "needs setup" and opens the setup wizard.
- cPanel servers: single sign-on links are accepted only as https addresses on the server's own host and cPanel port, and new account usernames and domains are validated before WHM is called.
- cPanel servers: when a create call and the follow-up lookup are both lost, setup answers 503 `PROVISIONING_OUTCOME_UNKNOWN` (try again) and the service stays Pending.
- Services: hosting credentials are read from the control panel of the service's own server instead of fixed development values.
- Services: a terminated service no longer reaches the hosting panel, and the client area hides the webmail link and the password and SSH panels for it.
- Single sign-on: repeated sign-in attempts can no longer lock a browser out of the client area.
- Single sign-on: signing out at the provider now ends the admin session here too.
- Billing: a card payment finished after the client chose a bank transfer is no longer lost.
- Billing: a bank transfer nobody confirms lapses after the days set in the Bank Transfer integration (14 by default), and the invoice becomes open or Overdue again.
- Billing: an account credit note is refused while a gateway refund of the same invoice is pending; a client can hold at most `billing.credit.topup_max_open` unpaid top-up invoices (3 by default).
- Billing: the Credits Reviewer report lists every credit movement and the Sales Tax report subtracts the tax of account credit notes.
- Billing: renewal invoices for one client are raised under a lock, so a renewal can no longer be billed twice.
- Client portal: the header account menu and **Add another account** now sign in through the portal and return to it as the chosen account.
- Admin: the theme script is served as a file, so it is no longer blocked by the Content-Security-Policy.
- Admin: the container starts again when `DOCS_URL` or `CLIENT_BASE_URL` is left empty.
- Admin: the product form and the client external account card clear a field's API message when the field is edited.

## 0.4.0 (2026-11-05) {#v0-4-0}

**Upgrade notes**

- The built-in Stripe and Inecobank card gateways are removed and no card plugin is publicly available yet. If you take card payments, stay on 0.3.1 until one is; without a plugin, checkout offers no card method (bank transfer keeps working).
- Saved card customer references are kept and moved to the payment plugin id `stripe`; if your card plugin has another id, rewrite `GatewayModuleId` in `GatewayCustomers` to it, or clients are asked for their card again.
- Uploaded plugins must be signed packages, or an administrator must switch on "Allow unsigned plugins" on the Plugins page and restart the server. Until then unsigned uploaded plugins are skipped at start.
- Run `scripts/check-duplicate-gateway-payments.sh` before upgrading; the upgrade stops and names gateway payment rows that share a reference. It works on a 0.3.x and a 0.4.0 database.
- Every database table, key, index and constraint is renamed to PascalCase in place, with data kept. Update your own SQL, reports and scripts; a dump taken before the upgrade restores only onto the previous version.
- Set the now required configuration before the first start: `ENCRYPTION_KEY` in every environment, `SESSION_ENCRYPTION_KEY` for client app sessions, `EDGE_SCHEME`, the trusted proxy counts under `RateLimit`, and absolute `Cors:AllowedOrigins` entries. In Production the API refuses to start while a secret holds a placeholder value.
- Client portal sessions are now stored in Redis: set `NUXT_SESSION_REDIS` to the same value as `REDIS_CONNECTION`. The client sign-on secret is one variable, `CLIENT_HOSTPANEL_SECRET`; `SSO_CLIENT_SECRET` is no longer used.
- The first update signs every admin panel user out once, because the newer sign-on package scopes its session cache keys per product.
- After upgrading, list overdue invoices with the rollout query from CHANGELOG.md before the first 09:00 run: every Active service on an invoice overdue by more than 3 days is then suspended. Set `OverrideAutoSuspend` or `SuspendUntil`, or settle the invoice, where that is not wanted.
- On first deploy any service whose `NextRenewalAt` is already in the past gets a renewal invoice at once. Set `Notifications__AdminEmail` (or rely on `Notifications__ContactEmail`) so renewal alerts reach a person.
- Services suspended before this release have no recorded suspension source, so no payment lifts them automatically; review them by hand.
- The plugin SDK is renamed from `Innovayse.SDK` to `Hostpanel.Sdk` (package, assembly and namespaces). Plugins must rebuild against it; the host refuses a package shipping either `Hostpanel.Sdk.dll` or the old `Innovayse.SDK.dll`.
- API changes for integrators: billing cycles are sent as `Monthly` or `Annual` and domain actions as `Register`, `Transfer` or `Renew`; paged lists answer `{ items, pageNumber, pageSize, totalCount, totalPages }`; liveness is `GET /health`; `GET /api/products` is admin-only (public catalog: `/api/public/products`); admin API shapes are nested. See the API reference.
- Migration tool: update the addon on the source system before running a new import.

**Added**

- Plugins: signed packages with a detached Ed25519 signature (`plugin.sig`) checked at install and every start against maintainer keys and operator keys under `PluginSigning:OperatorKeys`; "Allow unsigned plugins" is off by default and audited.
- Plugins: payment providers are external plugins on `Hostpanel.Sdk` 3.1.0, with stored credentials charged for renewals, payment callbacks, plugin icons, install from a registry, import of services by external id, and settings with translations and a connection test.
- Plugins: fulfilment plugins run after payment, can cap a refund before money moves, and staff see and retry fulfilment on an invoice.
- Plugins: identity plugins resolve the caller first, plugin members reach the client portal and ordering, and their client is created on the first order.
- Plugins: runtime upgrades with manifest version 2 and hidden secret settings, calls routed through the host, a read-only host API and data store, per-plugin rate limits, streamed replies, plugin pages and slots, SSH access, call timeouts, refused plugins and staged upgrades.
- Admin: plugin widgets on the client summary page and the service detail page; each widget fails alone, and an operator can bind a widget to products or hide it (the widget body renderer is still to come).
- Billing: quarterly, semi-annual and biennial cycles beside monthly and annual, with per-cycle product prices, a cycle choice on plan pages and at checkout, and renewal periods of 3, 6 and 24 months.
- Billing: a recurring billing engine raises a renewal invoice 14 days before a service or domain is due (`billing.renewal.invoice_days_before`), sends reminders 7, 3 and 1 days before, applies credit automatically, and extends the service only once the invoice is paid.
- Billing: any overdue invoice gets a grace period (`billing.renewal.suspend_after_overdue_days`, default 3) before only the services on its lines are suspended; payment lifts that suspension.
- Billing: invoices download as PDF from the admin invoice page and the client portal, with DRAFT, CANCELLED and REFUNDED stamps; size and concurrency limits are set under `InvoicePdf__*`.
- Billing: digital products with SKU, metadata and grace period skip provisioning and lapse with the subscription, and staff can set a client's external account.
- Billing: operators set a sort order and a featured flag per product; plans are ordered from Starter to Reseller.
- Hosting: customers add and revoke ED25519 SSH keys for their hosting account in the client portal (Services, SSH Keys); off on every server until an administrator enables it, and a private key is never stored.
- Hosting: SSH key agent for managed servers, connected from Servers, SSH with a per-server management key, a checksummed one-command installer, a pinned host key and a required test; profiles for CWP and plain Linux.
- Hosting: suspending a service takes its SSH keys off the server, unsuspending restores them, and terminating revokes them. Suspend through HostPanel, not in the panel.
- Admin: Servers, SSH shows ready-made firewall and `PerSourcePenaltyExemptList` lines once `SSH_AGENT_SOURCE_ADDRESSES` is set, and a failed host key read says whether the endpoint did not answer, refused the port or hung up.
- Hosting: SSH key agent 1.2.0 adds optional jailed SSH enrolment (`jail_enrol`), off by default.
- Client portal: a "Deploy automatically from GitHub or GitLab" guide with a ready GitHub Actions workflow and GitLab CI job filled in with the account's host, port and username.
- `PanelNetwork:HostAddresses` (`PANEL_HOST_ADDRESSES`) reaches a control panel's API over a VPN address while the hostname is kept for requests and TLS.
- Hosting: Plesk servers can provision hosting accounts, a product with no server group goes onto any supported panel, and staff can add a service for an account that already exists.
- Storefront: testimonials, partners, projects and FAQs in English, Russian and Armenian, managed under "Storefront content" in the admin; the content ships empty.
- Storefront: a new logo, the classic template as default with a redesign, home sections with toggles and Locations, a configurable contact email and phone, a header account menu and a Knowledge base footer link.
- Admin: light, dark and system theme, a notice when a newer release exists, left-aligned tables with row actions in a menu, and client pages that work on a phone.
- Invoice PDFs print characters the bundled fonts lack (Arabic, Hebrew, CJK, emoji) as a replacement character rather than blanks.
- Documentation website: install, upgrade, backup, configuration, guides for staff and customers, servers and SSH key agent, payment plugins, migration, translating Hostpanel, and an API reference.

**Changed**

- Payments: gateway reconciliation keeps asking the gateway about a payment still pending after 24 hours, with a doubling wait, and staff are mailed once.
- Billing: automatic termination of a long suspension waits `billing.renewal.terminate_after_suspended_days` (default 14), and staff are mailed when the hosting account cannot be removed.
- Billing: domains are no longer renewed for free; auto-renewal bills the client and the registrar is called only once the invoice is paid, and a failed registrar renewal alerts staff.
- Billing: an overdue invoice with no service lines no longer suspends every service of the client, and a manually suspended service stays suspended unless it is on an overdue invoice without `OverrideAutoSuspend` or a future `SuspendUntil`.
- Billing: cancelling a renewal invoice does not stop the renewal; set `AutoTerminateEndOfCycle` or open a cancellation request. A service billed by hand (`AutoRenew` off) is never suspended or terminated automatically.
- Billing: an invoice with a recorded payment can no longer be cancelled, a payment or credit above the amount due is refused, and an invoice is marked paid only when nothing is left to pay.
- Billing: a new order's service is set up only after its first invoice is paid; deleting or cancelling an order also cancels its open invoice; imported services and domains send no notifications.
- Billing: orders, quotes and transactions record their currency, admin totals add every currency in the base currency, and currency changes follow stricter rules.
- Service status changes follow a fixed table, ask the hosting panel exactly once, and keep the status with a 502 when the panel refuses.
- Admin: accepting an order answers 200 with the lines that could not be fulfilled, and the Reseller role no longer reaches staff routes.
- Security: an account is locked for a while after repeated failed sign-ins (HTTP 423), forgot password always answers 200, and sign-in is stricter with a nonce and issuer and ID token checks.
- Trusted proxies are configured under `RateLimit` with `KnownProxies` and `KnownNetworks`; `TrustedProxyCount` defaults to 0. Anonymous order endpoints are rate limited, and a 429 carries the standard error body.
- Client portal: purchase permissions are respected, the dashboard counts every unclosed ticket, a client no longer sees a draft invoice, and email is sent in the recipient's language when a template exists.
- Recurring jobs may run as long as their lease (`ScheduledJobs:LeaseMinutes`), and messaging is durable through the PostgreSQL outbox.
- Production containers have memory and CPU limits and rotated logs, and the API keeps memory flat after a restart.
- Settings: hero stats, badge, contact channels and site name come from settings (`portal.*`); sections with no content are hidden. The demo site name is "Hostpanel Demo" and no operator brand is hard-coded.
- Demo mode seeds a fixed, maximal sample data set that is reset on schedule.
- `Cors__AllowedOrigins__N` entries must be absolute origins, and the setup token is required in every mode.
- Migration tool: product prices come from the source's default currency, a cycle the source does not sell is imported without a price, the addon download works in the published image, and `MigrationPlugin__Path` can point it elsewhere.
- Email templates are kept per language, and a partially refunded invoice keeps its own state.

**Removed**

- The built-in embedded card flow: `create-payment-intent`, `confirm-payment`, `POST /api/me/invoices/{id}/pay` and the `api/me/payment-methods` endpoints. Cards use the redirect flow and the payment plugin's stored credentials (`api/me/stored-payment-methods`).
- The built-in Stripe and Inecobank providers, the Stripe SDK, the `STRIPE_PUBLISHABLE_KEY` setting and the Stripe hosts in the default Content-Security-Policy.
- The sample storefront content that came with the repository, `POST /api/clients` (clients register instead) and the slide image upload endpoint.

**Fixed**

- Billing: a partial payment no longer marks an invoice Paid; it stays Unpaid or Overdue, every way of paying the rest charges only what is still due, and the portal shows `amountDue`.
- Billing: free orders ($0 total) are settled at checkout and fulfilled at once.
- Billing: recurring jobs no longer stop for good after one failed run, and the domain expiry check now runs daily.
- Billing: a quote total rounds once to the currency minor unit like an invoice, and quotes keep line discounts when they become an invoice.
- Billing: a replayed gateway payment is never refunded, and staff are alerted about credited gateway payments and payments reported paid without a reference.
- Domains: paid registrations, transfers and renewals are no longer faked when Name.am or Namecheap is unconfigured or refuses them; the order is refunded and the change is not saved.
- Domains: registrar purchases are safer to retry, refused purchases say why (`REGISTRAR_DOMAIN_UNAVAILABLE`, `REGISTRAR_INSUFFICIENT_FUNDS`), and a domain without a registrar reference is refused renewal (`DOMAIN_NO_REGISTRAR_REF`).
- Client portal: sessions no longer end when the access token expires; tokens are kept server-side and the browser holds one small httpOnly cookie.
- Client portal: accounts that staff link to a client, and a customer's first order, now grant the Client role, so portal pages no longer answer 403.
- Client portal: a failed silent sign-in shows a sign-in prompt, and prices for a client whose currency differs from the base currency show in their own currency after a full page load.
- Client portal: the setup wizard provisions on a server from the product's server group, and a first order no longer fails when it races the client record.
- Hosting: SSH key agent 1.2.1 and 1.2.2 give jails `uname`, `id`, `hostname`, `rsync`, `tar`, `gzip` and `unzip`, so logins print no errors and CI jobs can deploy over SSH.
- Hosting: server selection follows the server group fill type, and a CWP7 connection test refused by the panel logs CWP7's reason.
- Admin: the SSH key dialog no longer answers 500, Offline CC processes a payment, and migration import retries no longer duplicate announcements, downloads and ticket replies.
- Admin: the menu no longer lags on a slow connection (compressed bundle, preloaded screens, a progress bar), sign-in returns to the requested page, and tickets, selections, forecasts and invoice formatting are corrected.
- Storefront: the billing toggle, order numbers from a database sequence, themes, legal pages, catalogue, domain check, mobile drawer and phone country picker are fixed.

**Security**

- Integration secrets are no longer sent to the browser in plain text; secret settings are write-only, and saving accepts only an integration's own declared keys with typed values.
- The client portal enforces the permissions of linked users on the server (403 `CLIENT_PERMISSION_DENIED`), a client's status is enforced, and accounts without the Admin role are kept out of the admin panel.
- A refused client plugin call no longer reveals which plugins are installed; sign-on tokens are accepted only when issued to the configured client; gateway payments carry an attempt id so duplicated callbacks match the right attempt.
- The demo network is pinned to a fixed address range and cannot reach production services.
- General hardening of authorization, input validation and session handling across the API, client portal and admin panel; upgrading is recommended.

## 0.3.1 (2026-10-18) {#v0-3-1}

**Fixed**

- The client image is now published for `linux/arm64`, built on native arm64 runners.

## 0.3.0 (2026-10-18) {#v0-3-0}

**Upgrade notes**

- Configuration is now read from environment variables only.
- The client and admin images are configured at runtime, so one image serves any deployment.
- The Docker layout was reorganised; review your compose files when upgrading.

**Added**

- One-command install script with automatic HTTPS.
- Docker Hub images for each surface: `innovayse/hostpanel:api-<version>`, `innovayse/hostpanel:client-<version>` and `innovayse/hostpanel:admin-<version>`.
- Demo mode for public showcase instances; demo host ports are bound to loopback only.
- Backchannel logout: signing out of the identity provider also ends the HostPanel session.

**Changed**

- Docker layout reorganised to follow the repository rules.
- Configuration comes from environment variables only.
- The client and admin frontend images are configurable at runtime.

**Fixed**

- Client portal: sends the CSRF header on state-changing requests.
- Client portal: missing Russian translations added.
- Admin: breadcrumb ids are always numbers.
- Release blockers fixed: `Innovayse.Auth` 3.1.0 and demo stack isolation.

## 0.2.0 (2026-10-15) {#v0-2-0}

**Upgrade notes**

- Set `Auth:Mode` explicitly; it is no longer guessed. `AUTH_MODE` switches between SSO and local sign-in (the admin panel cannot be signed into in local mode).
- The default billing currency is configuration-driven and defaults to AMD.
- A client's billing currency is chosen once and locked after the first invoice.
- Database migrations were reset to a single `InitialSchema`.
- State-changing requests now require the CSRF header.

**Added**

- Multi-currency pricing: a base currency plus rated currencies, a price per currency and billing cycle for every product, and every invoice created in its payer's currency.
- Admin: currency administration with exchange rates from the Central Bank of Armenia and bulk price update.
- Orders are priced from the payer's currency and refused when no price exists for it.
- Inecobank hosted-page payment gateway plugin, with a redirect payment plugin contract in the SDK, dynamic payment methods and a reconciliation job.
- Billing: saved payment methods with Stripe, orders, Stripe payments and a support module.
- Billing: billable items, quotes, client transactions, provisioning commands and service management.
- Admin: Reports module with 37 reports and reusable filters.
- Admin: Downloads module in Support, and slide management with translations and drag-and-drop.
- CWP7 provisioning, control-panel auto-login and domain management; TLD pricing management; Name.am test-mode toggle.
- Single sign-on for the client portal and admin panel, with account chooser, switch-account and dual authentication (local JWT for the admin panel, SSO for the client portal).
- Client portal: TOTP two-factor authentication, shown in the admin client list.
- WHMCS migration system with a WHMCS plugin.
- Client portal: switchable storefront templates (aurora and nova), a free-plan block, a plan comparison table built from product specifications and starting TLD prices under the homepage domain search.
- Branding: brand colours and typefaces, light/dark logo pair, storefront icon set generated from uploads, site identity and colour mode; every e-mail uses the storefront's brand.
- Tracking and live chat configured from settings, with the tracking tag behind cookie consent.
- App launcher in the portal header, fetching its app list from the main API.
- Admin: translations (vue-i18n), a real notification feed with clickable items and a "View all notifications" page, connection-test progress and results, and editing of seeded settings.
- `/health` endpoint, production deployment setup and install script, and the hostpanel logo and favicon.
- Ticket notifications and Namecheap e-mail, contact and DNS APIs.

**Changed**

- Create endpoints return 201.
- The admin panel signs in through the platform session.
- Responsive breakpoints and mobile viewport handling are standardised.
- Docker Compose services are named after their containers, and browser-facing addresses use hostnames, not ports.
- Database queries over several collections are split by default.

**Removed**

- Business e-mail domain and mailbox management.
- Local authentication and 2FA frontend in SSO mode.

**Fixed**

- Billing: a gateway is no longer offered when it charges in a currency the payer is not billed in; checkout lists only gateways the admin enabled.
- Billing: payments with a mismatched currency are refused, refunds go through the gateway that took the money, and a payment is no longer recorded twice.
- Client portal: forgot-password goes to SSO in `sso` mode, and the SSO profile shows billing fields and 2FA status.
- Client portal: first order works for a signed-in user without a client record, and the announcements list no longer fails.
- Client portal: live chat works again, plan descriptions render as text, plan specifications are no longer cached for an hour, and the sitemap has a canonical origin.
- Admin: integration logos render, an unsaved setting is kept when saving fails, and the admin SPA is marked noindex.
- Support ticket department picker is no longer empty; the client list and SSL report no longer fail under concurrency.
- Name.am settings are read from the admin page and probed live; domain workflow fixes (duplicates, setup pre-fill, pricing currency).
- WHMCS migration maps hosting products to SharedHosting; the registrar module is accepted in any casing; a second specification line under the same label is refused.
- Small favicons no longer alias.
- CWP7 control-panel auto-login uses the correct route.

**Security**

- Five unauthorised routes closed and free renewals stopped; validation wired and refusals localised.
- OAuth state CSRF protection added.

## 0.1.0 (2026-05-15) {#v0-1-0}

**Added**

- Initial open-source release under AGPL-3.0: API, client portal and admin panel.
- Issue templates and a pull request template.

**Fixed**

- Backend sources were tracked as a submodule; they are now part of the repository.
- Repository URLs in the README and clone instructions.
