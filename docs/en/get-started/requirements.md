---
title: Requirements
description: "What a Hostpanel server needs: Linux with Docker and Compose v2, CPU, memory and disk, two DNS host names, open ports, TLS, outgoing connections and an SMTP relay."
keywords: "requirements, system requirements, docker, compose v2, ports, dns, tls, hostpanel server"
---

# Requirements

This page lists what a server needs to run Hostpanel in production, and what a machine needs to run the development stack.

## Server

| | Requirement |
|---|---|
| Operating system | Linux. The published images are built for `linux/amd64` and `linux/arm64`. |
| Container engine | [Docker Engine](https://docs.docker.com/engine/install/) with the daemon running |
| Compose | The [Compose v2 plugin](https://docs.docker.com/compose/install/): the `docker compose` command, not the old `docker-compose` |
| Tools for the installer | `curl` and `openssl`. The installer checks for `docker`, `docker compose`, `curl` and `openssl` and names any that is missing. |

Everything else (PostgreSQL 17, RabbitMQ 3.13, Redis 7.4, the Caddy edge and the three Hostpanel images) runs in containers. Nothing has to be installed on the host apart from the items above.

## CPU, memory and disk

The stack runs seven containers: the API, the client portal, the admin panel, PostgreSQL, RabbitMQ, Redis and the edge proxy. The installer does not check the size of the server, so size it from the limits the compose files set:

- The compose file with the bundled nginx edge (`docker-compose.prod.yml`) caps the API at 2 CPUs and 2 GB of memory, the client portal at 1 CPU and 2 GB, the admin panel at 1 CPU and 1.5 GB and the edge at 256 MB, and reserves about 1.5 GB for these four together. The database, the queue and the cache come on top.
- The installer's stack (`docker-compose.hub.yml`) sets no container limits. The API's .NET heap is capped at 75 % of its container memory (`API_GC_HEAP_HARD_LIMIT_PERCENT`).

As a starting point, plan **2 CPU cores and 4 GB of memory** for a small installation, and more as the number of clients, services and plugins grows.

For disk, leave room for:

- the images of the seven containers;
- the database volume (`hostpanel_pgdata`), which grows with your clients, invoices and tickets, and the volumes for uploaded branding files and plugins;
- the `backups/` folder of the install directory: the installer dumps the database before every upgrade and keeps the 5 newest dumps plus the oldest dump of each of the 10 newest versions (`--keep`, `--keep-versions`), see [Upgrade](/operators/upgrade).

## DNS

Two host names that point at the server (A or AAAA records), for example:

- `panel.example.com` for the client portal (`DOMAIN`);
- `admin.example.com` for the admin panel (`ADMIN_DOMAIN`).

They must be different: the admin panel is built for the root path and needs a host of its own. The installer refuses the same name for both.

## Ports and TLS

| Mode | Inbound ports | Certificates |
|---|---|---|
| Automatic TLS (default) | **80** and **443**, free and reachable from the internet | The bundled Caddy edge obtains and renews Let's Encrypt certificates for both host names. `ACME_EMAIL` is the certificate contact. |
| `--no-tls` (`HOSTPANEL_TLS=off`) | **8080**, reached by your own proxy | Your own TLS proxy in front of the stack terminates HTTPS, see [Without TLS](/operators/install#without-tls). |

No other port has to be open. PostgreSQL, RabbitMQ and Redis are reached only inside the stack's Docker network.

## Outgoing connections

The server needs to reach:

- Docker Hub, to pull the images;
- Let's Encrypt, in the automatic TLS mode;
- your SMTP relay (see below);
- the APIs of your control panel servers and of the gateways and registrars your plugins talk to.

Two daily jobs also go out to the internet: the release check (one HTTPS request to `api.github.com`) and the exchange rate update. On a server without outgoing internet access, turn them off with `DISABLE_RELEASE_UPDATE_CHECKS=true` and `DISABLE_EXCHANGE_RATE_UPDATES=true`. A plugin registry is contacted only when you switch one on, see [Plugin registry](/operators/plugin-registry).

## Mail

An SMTP relay for outgoing mail such as account verification, password resets and invoices. The installer leaves `SMTP_HOST` empty and prepares port 587 with STARTTLS (`SMTP_ENCRYPTION=tls`). Until you set a relay, no mail is sent, see [Set up mail](/operators/install#set-up-mail).

## Control panel servers

Hostpanel creates hosting accounts on your servers through control panel plugins. To sell hosting you need at least one server with a supported panel and its API credentials, for example a WHM user and API token for cPanel with the `hostpanel-cpanel` plugin, see [Servers and server groups](/servers/servers).

## Development machine

To work on Hostpanel itself you need only Docker with Compose v2: the development stack builds and runs every part in containers. It needs about 8 GB of free memory (the dev compose file caps its containers at about 7.5 GB together) and the ports `3001`, `5174` and `5149` free. See [Run Hostpanel locally](/developers/local-dev).

In GitHub Codespaces, pick a machine with 4 cores or more. The running stack uses about 18 GB of the 32 GB disk.

Without Docker you need the .NET 9 SDK, Node.js 22 or later, yarn and PostgreSQL 17, plus RabbitMQ and Redis.
