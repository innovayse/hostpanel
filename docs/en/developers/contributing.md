---
title: Contributing
description: "How to contribute to Hostpanel: ways to help without code, the development setup, branches, code standards, commit messages, pull requests and the documentation site."
keywords: "contributing, pull request, develop branch, conventional commits, code standards, hostpanel"
---

# Contributing

Hostpanel is built by a small team, and every issue, fix, translation and review makes a difference. This page summarises [CONTRIBUTING.md](https://github.com/innovayse/hostpanel/blob/develop/CONTRIBUTING.md) in the repository, which is the reference when the two disagree.

By contributing you agree that your contribution is licensed under the [AGPL-3.0-or-later](https://github.com/innovayse/hostpanel/blob/develop/LICENSE), like the rest of the project. Everyone taking part follows the [Code of Conduct](https://github.com/innovayse/hostpanel/blob/develop/CODE_OF_CONDUCT.md).

## Ways to help without code

- **Report a bug or request a feature** through the [issue forms](https://github.com/innovayse/hostpanel/issues/new/choose). A bug report needs steps to reproduce, the expected and the actual behaviour, and your environment.
- **Translate**: the admin panel strings live in `admin/src/locales/<lang>/<area>.json` and the client portal strings in `client/locales/<lang>/`. See [Translating Hostpanel](./translating) and [Add a new language](./add-language).
- **Improve the docs**: if a page tripped you up, it will trip the next reader too. See [The documentation site](#documentation-site) below.
- **Answer questions** in [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions).

## Your first code contribution

1. Pick an issue labelled `good first issue` or `help wanted` and leave a comment that you are taking it.
2. Fork the repository and branch from **`develop`**, not `main`.
3. Make your change, run the tests and open a pull request **against `develop`**.

For anything bigger than a bug fix, such as a new payment gateway, registrar or control panel, open an issue first so the approach is agreed before you spend time on code. Most of these are plugins, see [Write a plugin](./write-a-plugin).

## Development setup

Start the development stack as described in [Run Hostpanel locally](./local-dev). A clone builds and runs with `AUTH_MODE=local`; you need no token or account.

The plugin SDK in `backend/src/Hostpanel.Sdk` is a git submodule of [innovayse/hostpanel-sdk](https://github.com/innovayse/hostpanel-sdk). Clone with `git clone --recurse-submodules`, or run `git submodule update --init` after a plain clone and after every pull that moves the submodule. A change to the SDK itself is a pull request in that repository; when the host must support it too, open a matching pull request here that moves the submodule, and mention each pull request in the other.

While the development stack is up, run the backend tests **inside** the API container:

```bash
docker compose -f docker/docker-compose.shared.yml -f docker/docker-compose.dev.yml exec hostpanel-api dotnet test tests/Innovayse.Hostpanel.Integration.Tests
```

Running `dotnet test` or `dotnet restore` on the host against the same tree writes into each project's `obj/` folder, which the container's `dotnet watch` polls, and the API stops while it rebuilds. All checks are listed in [Tests and checks](./tests).

## Branches and pull requests

1. Create a branch from `develop`: `feat/<name>` for a feature, `fix/<name>` for a bug fix.
2. Follow the code standards below.
3. Push and open a pull request against `develop`. `main` accepts merges only from `develop` and `hotfix/*` branches, and a CI check blocks anything else.
4. Fill in the pull request template and link the related issue.

Before you submit, check that:

- the code follows the style rules;
- `dotnet format` has been run for backend changes;
- there are no hard-coded secrets, credentials or environment-specific values;
- every new C# member has XML docs and every new exported TypeScript or Vue function has JSDoc;
- the description explains what changed and why.

## Code standards

The rules live in the `rules/` folder of the repository.

**Backend (C#)**

- Strict layer boundaries as in `rules/clean-architecture.md`, see the [Architecture overview](./architecture).
- C# 12 or later, primary constructors and records (`rules/csharp-style.md`).
- XML doc comments on every member, private ones included (`rules/xml-docs.md`).
- `dotnet format` before committing (`rules/dotnet-format.md`).
- Thin controllers: they only dispatch to the Wolverine bus and hold no business logic.

**Frontend (Vue and TypeScript)**

- Vue 3 Composition API with `<script setup lang="ts">` only, no Options API.
- JSDoc on every exported function, composable, store and type (`rules/jsdoc.md`).
- No `any` types.
- Every API call goes through a composable, never `$fetch` directly in a component.
- Tailwind CSS only, no inline styles.

## Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org/). The types are `feat`, `fix`, `docs`, `chore`, `refactor`, `test` and `ci`:

```
feat: add payment gateway plugin
fix: correct invoice total calculation on item removal
docs: update Quick Start setup steps
```

## The documentation site {#documentation-site}

The documentation is a VitePress site in `docs/`. The English pages are in `docs/en/`, the Russian and Armenian translations in `docs/ru/` and `docs/hy/`, see [Translating the documentation](./translating-docs). A new page also needs an entry in the sidebar (`docs/.vitepress/i18n/sidebar.json`) and a title in `en.json`, `ru.json` and `hy.json` in the same folder; the build fails on a page without a sidebar entry and on a broken link.

In `docs/`, `npm run dev` starts a local preview, `npm run build` builds the site and `npm test` runs its tests.

## Documentation site settings

The documentation site (VitePress, in `docs/`) reads two optional environment variables when it is built. Both have defaults for the public documentation site, so most contributors set nothing.

| Variable | Default | Meaning |
|---|---|---|
| `DOCS_BASE` | `/docs/` | URL path the site is served under, with a leading and a trailing slash. Also used for the favicon link. Use `/` on a custom domain. |
| `DOCS_SITE_URL` | `https://hostpanel.innovayse.com/docs` | Public origin plus base path, without a trailing slash. Used for the canonical links, the social preview image URLs and the sitemap (`sitemap.xml` under the base path). Keep it in step with `DOCS_BASE`. |

For example, to build a copy served from the root of your own domain:

```bash
DOCS_BASE=/ DOCS_SITE_URL=https://docs.example.org npm run build
```

## Questions and security

Ask in [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions). Report a security issue as described in [SECURITY.md](https://github.com/innovayse/hostpanel/blob/develop/SECURITY.md), not in a public issue.
