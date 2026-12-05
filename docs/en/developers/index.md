---
title: Developers
description: "Developer guide to Hostpanel: architecture, backend and frontends, the local development stack, tests, contributing, translations and writing and publishing plugins."
keywords: "developers, hostpanel architecture, contributing, plugin sdk, write a plugin, local development"
---

# Developers

This section is for people who change Hostpanel itself or extend it with plugins. Hostpanel is open source under the AGPL-3.0 and developed on GitHub at [innovayse/hostpanel](https://github.com/innovayse/hostpanel). The plugin SDK, `Hostpanel.Sdk`, is MIT-licensed and published as a NuGet package.

## The codebase

| Folder | What it holds |
|---|---|
| `backend/` | The API: ASP.NET Core 9, Wolverine, EF Core and PostgreSQL, in Clean Architecture layers. The plugin SDK is the git submodule `backend/src/Hostpanel.Sdk`. |
| `client/` | The client portal: Nuxt 4, Vue 3, TypeScript, Tailwind and Pinia, server-rendered, with switchable storefront templates. |
| `admin/` | The admin panel: a Vite, Vue 3 and TypeScript single-page app served by nginx. |
| `docker/` | The compose files of every stack (development, production, the installer's stack and the demo) and the edge proxy configs. |
| `docs/` | This documentation site (VitePress), in English, Russian and Armenian. |
| `rules/` | The coding rules: architecture, C# and Vue style, XML docs and JSDoc. |

## Understand the code

- [Architecture overview](./architecture): the pieces, the layers and the rules that keep them apart.
- [Backend](./backend): how a request travels from a controller through the message bus to a handler and back.
- [Frontends](./frontends): data flow and conventions in the admin panel and the client portal.
- [Where a new feature goes](./new-feature): the file for every kind of change, with a worked example.

## Work on Hostpanel

- [Run Hostpanel locally](./local-dev): start the full development stack with Docker Compose.
- [Tests and checks](./tests): every check CI runs and how to run them.
- [Contributing](./contributing): branches, code standards, commit messages and pull requests.
- [Linking the demo, admin panel and client portal](./integrations): the addresses that tie the three apps and the demo together.

## Languages

- [Translating Hostpanel](./translating): fix or complete a translation in the admin panel, the client portal or the API's error messages.
- [Add a new language](./add-language): add a language to every part of the product.
- [Translating the documentation](./translating-docs): how the docs are organised per language and how to translate a page.
- [Documentation versions](./documentation-versions): how the docs are published per release.

## Plugins

Payment gateways, domain registrars, control panels and other extensions are plugins: .NET class libraries built on `Hostpanel.Sdk` and loaded at run time.

- [Write a plugin](./write-a-plugin): plugin types, the `plugin.json` manifest, settings, capabilities, packaging and testing.
- [Publishing a plugin](./publishing-a-plugin): sign, version and package a plugin and upload it to a registry.
- [Plugin registry contract](./plugin-registry-contract): the endpoints a plugin registry serves so Hostpanel can browse and install from it.

The REST API that the panels and plugins use is described in the [API reference](/api-reference/).
