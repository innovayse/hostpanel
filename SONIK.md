# SONIK.md: HostPanel instructions for Sonik AI

Sonik AI ([sonikai.io](https://sonikai.io)) reads this file before it starts work in this repository. Other coding
agents can read it too. Keep it short. The full rules are in [`rules/`](rules/). More notes and step-by-step workflows
are in [`.sonik/`](.sonik/).

## What this project is

HostPanel is self-hosted billing, domain and provisioning software for web hosting companies. It is licensed under
AGPL-3.0-or-later. The plugin SDK in `backend/src/Hostpanel.Sdk` is a git submodule under the MIT licence.

| Part | Path | Stack |
|---|---|---|
| API | `backend/` | ASP.NET Core 9, Wolverine, EF Core, PostgreSQL, Clean Architecture |
| Client portal | `client/` | Nuxt 4, Vue 3, TypeScript, Tailwind, Pinia |
| Admin panel | `admin/` | Vite, Vue 3, TypeScript, Tailwind |
| Docs site | `docs/` | VitePress, in English, Russian and Armenian |
| Compose stacks | `docker/` | See `docker/README.md` |

## Read before you change code

1. [`rules/project.md`](rules/project.md): the rules for this project. It is long, so search it for the area you
   are changing.
2. [`rules/clean-architecture.md`](rules/clean-architecture.md), [`rules/csharp-style.md`](rules/csharp-style.md),
   [`rules/dotnet-format.md`](rules/dotnet-format.md) and [`rules/xml-docs.md`](rules/xml-docs.md) for the backend.
3. [`rules/vuejs-style.md`](rules/vuejs-style.md) and [`rules/jsdoc.md`](rules/jsdoc.md) for `client/` and `admin/`.

## Rules that always apply

- **Document all code.** Every file, type, member, component and composable needs a doc comment. The backend builds
  with `TreatWarningsAsErrors`, so a public member without docs breaks the build.
- **Start from `develop`.** Make a branch from `develop` and open the pull request against `develop`, never `main`.
- **Follow the backend shape.** Each use case is one handler in `<Feature>/{Commands,Queries}/<UseCase>/`. Every port
  lives in `Application/Common/Interfaces/`. There are no repositories, no `*Request` types and no primary
  constructors on handlers or controllers. A refusal the handler can foresee returns `Result.Failure`.
- **The API sends the finished error sentence.** When you add an error code, add its sentence to
  `ErrorMessages*.resx` in en, ru and hy. The frontends do not translate error codes.
- **Keep the core free of plugin code.** Name no deployment-specific plugin and no vendor in the host. Payment
  gateways, registrars and control panels are installed as plugins.
- **Change the SDK in its own repository.** Make SDK changes in
  [innovayse/hostpanel-sdk](https://github.com/innovayse/hostpanel-sdk) first. Then move the submodule here.
- **Keep secrets and private data out.** This repository is public. Do not commit hosts, tokens, customer data or the
  details of a private deployment.

## Run and check

```bash
git submodule update --init                      # the SDK; the backend does not build without it
cd docker && cp .env.example .env
docker compose -f docker-compose.shared.yml -f docker-compose.dev.yml up -d
```

- Client portal: http://localhost:3001
- Admin panel: http://localhost:5174
- Swagger: http://localhost:5149/swagger
- Development admin: `admin@example.test` / `Admin123!`

Check only what you changed:

| Changed | Check |
|---|---|
| `backend/` | `dotnet build` and the tests of the area, run with `dotnet test --filter`. The integration tests need Docker, because they use Testcontainers. |
| `client/` | `yarn lint` and `yarn test` in `client/` |
| `admin/` | `npm run lint` and `npm run test` in `admin/` |
| `docs/` | Update the matching pages in `docs/en`, `docs/ru` and `docs/hy` |

## Work on an issue

Follow [`.sonik/workflows/fix-an-issue.md`](.sonik/workflows/fix-an-issue.md).
