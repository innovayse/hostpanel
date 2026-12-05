---
title: Get started
description: "Start with Hostpanel, the self-hosted billing, domains and provisioning panel for web hosting companies: what it is, what you need and how to install it."
keywords: "get started, hostpanel, self-hosted billing, hosting control panel, install"
---

# Get started

Hostpanel is self-hosted billing, domain and provisioning software for web hosting companies. One stack gives you a client portal where customers order, pay and manage their services, an admin panel for your staff, and the API behind both. It runs on your own server with Docker and is licensed under the AGPL-3.0.

## What you get

- **Client portal**: a server-rendered storefront and client area. Customers order hosting and domains, pay invoices, manage their services and domains and open support tickets. Three storefront templates can be switched and branded without code, see [Storefront and branding](/operators/storefront).
- **Admin panel**: clients, orders, invoices, products, domains, support tickets, announcements, email templates, reports and settings, see the [Staff guide](/staff/).
- **API**: the backend both panels use. Its endpoints are listed in the [API reference](/api-reference/).
- **Plugins**: payment gateways, domain registrars and control panels are plugins built on the plugin SDK. Bank transfer is built in; every online gateway, registrar and control panel (cPanel included) is installed as a plugin, see [Payments](/payments/) and [Servers and SSH](/servers/).

## The pieces on your server

The stack is a set of Docker Compose services:

| Service | Role |
|---|---|
| `hostpanel-api` | The API, background jobs and the plugins |
| `hostpanel-client` | The client portal |
| `hostpanel-admin` | The admin panel |
| `hostpanel-db` | PostgreSQL database |
| `hostpanel-rabbitmq` | Message queue between the API and its workers |
| `hostpanel-redis` | Sessions and shared cache |
| `hostpanel-caddy` | Edge proxy that serves both host names and obtains the HTTPS certificates |

The client portal and the admin panel each need a host name of their own, for example `panel.example.com` and `admin.example.com`.

## Where to start

1. Check the [Requirements](./requirements): a Linux server with Docker, two DNS names and open ports.
2. Follow the [Quick start](./quick-start): install with one command, create the first administrator and take a test order through to a provisioned service.
3. For the details of each step, read the [Operators guide](/operators/): install options, configuration, upgrades and backups.

Moving from another billing system? Read [Migration](/migration/) before you take real customers.
