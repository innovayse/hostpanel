---
title: Operators guide
description: "Guide for the people who run a Hostpanel server: install, configure, upgrade, back up and roll back the stack, set up the storefront and install plugins."
keywords: "operators guide, install hostpanel, configuration, upgrade, backup, rollback, plugin registry"
---

# Operators guide

This section is for the person who runs the Hostpanel server: installs it, keeps it up to date and backs it up. It covers the Docker stack, the `.env` file and the install script. The day-to-day work in the admin panel (clients, orders, invoices, products) is in the [Staff guide](/staff/).

Check the [Requirements](/get-started/requirements) first. For a guided first install that ends with a provisioned test service, follow the [Quick start](/get-started/quick-start).

## Install and configure

- [Install Hostpanel](./install): the one-command installer and its options, automatic TLS or your own TLS proxy, a manual install with docker compose, mail and the first administrator account.
- [Configuration reference](./configuration): every `.env` setting the stack reads, with defaults, required secrets and the startup refusals.
- [Storefront and branding](./storefront): choose a client portal template, set the logo, colours and fonts, and control what the public storefront shows.

## Keep it running

- [Upgrade](./upgrade): move to a newer release with the installer or by hand, and what to check before and after.
- [Back up and restore](./backup): dump the database and the volumes, restore them and schedule backups.
- [Rollback](./rollback): go back to the previous version and its data after an upgrade.

## Plugins

- [Plugin registry](./plugin-registry): browse and install plugins from a registry, choose whom you trust and see the limits and errors.

Payment gateways, registrars and control panels are installed as plugins. How to configure them is in [Payments](/payments/) and [Servers and SSH](/servers/).

## The install directory

The installer puts everything in `/opt/hostpanel` (change it with `--dir`): `docker-compose.hub.yml`, the `Caddyfile`, the `.env` file with the generated secrets, and the `backups/` folder. Run every `docker compose` command from that directory, for example:

```bash
cd /opt/hostpanel
docker compose -f docker-compose.hub.yml ps
docker compose -f docker-compose.hub.yml logs -f hostpanel-api
```

Keep a copy of `.env` with your backups: it holds `ENCRYPTION_KEY`, without which the stored server passwords and API tokens cannot be read.
