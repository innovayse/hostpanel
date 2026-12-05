---
title: Linking the demo, admin panel and client portal
description: "How the Hostpanel client portal, admin panel, API and demo stack are tied together: host names, base URLs, allowed origins, cross-links and the isolated demo."
keywords: "integrations, client portal, admin panel, demo, CORS, base url, allowed hosts"
---

# Linking the demo, admin panel and client portal

Hostpanel is three apps on one API: the client portal (`client/`), the admin panel (`admin/`) and the API (`backend/`). A demo is the same three apps started as a separate stack. This page lists the settings that tie them together, so links, sign-in and mail work across them. All of them are in `docker/.env`; the full list is in the [Configuration reference](/operators/configuration).

## How the apps reach the API

```
Browser ──▶ edge proxy ──▶ panel.example.com  ──▶ hostpanel-client (pages, /api/portal/*)
                       │                       └▶ hostpanel-api    (/api/*, /uploads/*, /health)
                       └─▶ admin.example.com  ──▶ hostpanel-admin  (single-page app)
```

- **Client portal.** The portal's server routes call the API on the visitor's behalf, so the browser never calls the API directly for portal pages. The edge sends `/api/portal/*` to the portal and the other `/api/*` paths, uploads and `/health` to the API.
- **Admin panel.** The admin panel is a single-page app built for the root path, so it needs a host name of its own (`ADMIN_DOMAIN`). It calls the API under `/api`.
- **Plugins.** The panels call a plugin only through the routes its manifest declares, at `/api/client/plugins/{id}/...` and `/api/admin/plugins/{id}/ext/...`, see [Write a plugin](./write-a-plugin).

## The addresses that link them

| Setting | Used for |
|---|---|
| `DOMAIN`, `ADMIN_DOMAIN` | The public host names of the portal and the admin panel. The edge proxy serves and, with automatic TLS, obtains certificates for both. |
| `CLIENT_BASE_URL` | Absolute URL of the portal. The API builds the links it mails to clients from it (verification, password reset, invoices), allows it as a browser origin, and the portal uses it as its own public address. The admin panel resolves the storefront's relative image paths against it. |
| `ADMIN_BASE_URL` | Absolute URL of the admin panel. The API builds the links it mails to staff from it. |
| `EDGE_SCHEME` | `https://` or `http://`. The admin origin the API allows is built from it and `ADMIN_DOMAIN`. |
| `ALLOWED_HOSTS` | The host names the API answers to: the public hosts, the container name and `localhost`. |
| `DOCS_URL` | Address of the documentation site. When set, the admin panel and the portal show documentation and help links; empty hides them. |
| `BILLING_PORTAL_URL` | Optional address of an external billing portal. The API calls it, never the browser; empty hides every handoff link. |
| `NUXT_PUBLIC_PORTAL_HOSTING_DEMO_URL` | Optional address of a hosting demo site, linked from the products section of the portal's home page. |

The installer writes `DOMAIN`, `ADMIN_DOMAIN`, `CLIENT_BASE_URL`, `ADMIN_BASE_URL` and `ALLOWED_HOSTS` from your answers. When you change a host name later, change all of them together and restart the stack.

In the development stack the URLs are on `localhost`: the portal on port `3001`, the admin panel on `5174` and the API on `5149`. There the browser origins the API allows come from `CORS_CLIENT_ORIGIN`, `CORS_ADMIN_ORIGIN`, `CORS_STAGE_ORIGIN` and `PANEL_DEV_ORIGIN`.

## The demo

The demo runs the same images with demo mode on: payments, the registrar and provisioning are fakes, outgoing mail goes to the demo's own mail catcher, and the database is re-seeded every `DEMO_RESET_INTERVAL_HOURS` hours with fixed sample data. It is started as its own compose project next to anything else on the machine:

```bash
docker compose -p hostpanel-demo -f docker/docker-compose.shared.yml -f docker/docker-compose.prod.yml -f docker/docker-compose.demo.yml up --build
```

It is kept apart from a production stack on the same host:

- its containers and volumes are named `hostpanel-demo-*`, and it uses its own database (`POSTGRES_DB`), Redis and session key (`DEMO_SESSION_ENCRYPTION_KEY`);
- its public services sit on the dedicated external network `hostpanel_demo_edge`, never the production network;
- its ports are published on `DEMO_PUBLISH_ADDRESS` (loopback by default): the API on `DEMO_API_HOST_PORT` (5150), the portal on `DEMO_CLIENT_HOST_PORT` (3002), the admin panel on `DEMO_ADMIN_HOST_PORT` (5175) and the mail inbox on `DEMO_MAILHOG_UI_HOST_PORT` (8028).

The demo's own links are set by `DEMO_CLIENT_BASE_URL` and `DEMO_ADMIN_BASE_URL`, the bases of the links in its mail. The sign-in accounts come from `DEMO_ADMIN_EMAIL`, `DEMO_ADMIN_PASSWORD`, `DEMO_CLIENT_EMAIL` and `DEMO_CLIENT_PASSWORD` and are shown on the sign-in pages. To link a production storefront to a demo, set `NUXT_PUBLIC_PORTAL_HOSTING_DEMO_URL` on the production stack. The demo settings are described in [Demo mode](/operators/configuration#demo-mode).

## Integrations with other systems

Payment gateways, domain registrars, control panels and notification channels are not linked through these settings: each is a plugin that the operator installs and configures in the admin panel. See [Write a plugin](./write-a-plugin) to build one, [Payments](/payments/) and [Servers and SSH](/servers/) to configure them, and [Moving from WHMCS](/migration/from-another-system) for the import from WHMCS.
