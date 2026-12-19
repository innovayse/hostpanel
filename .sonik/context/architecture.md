# Architecture map

This is a short map to help you find your way. The rules themselves are in [`rules/project.md`](../../rules/project.md).

## Backend (`backend/src/`)

| Project | Holds |
|---|---|
| `SharedKernel/` | `BaseEntity`, `DomainException`, `IDomainEvent` and secret masking |
| `Shared/` | `BaseApiController`, `Result`, `ErrorResponse` and `ErrorBody`, middleware and resources |
| `Innovayse.Hostpanel.Domain/` | Entities, events and `Enums/` for each area. It references only the kernel. |
| `Innovayse.Hostpanel.Application/` | `<Feature>/{Commands,Queries}/<UseCase>/`, `Common/Interfaces/` (every port) and `Resources/` |
| `Innovayse.Hostpanel.Infrastructure/` | `AppDbContext`, migrations, the adapters for each capability and plugin loading |
| `Innovayse.Hostpanel.API/` | Thin controllers and the composition root (`Program.cs`) |
| `Hostpanel.Sdk/` | The plugin contract. It is a submodule. |

The tests are in `backend/tests/`:

- `Domain.Tests` holds the unit tests.
- `Architecture.Tests` holds the layer, naming and placement rules.
- `Integration.Tests` runs with Testcontainers.

## Frontends

- `client/` is the Nuxt 4 portal. Pages own their data and SEO. `templates/` holds the storefront designs you can
  switch between (`aurora`, `classic`, `nova`). `server/api/portal/` is the BFF in front of the API.
- `admin/` is the Vite single-page app. Its code is in `src/views`, `src/components/<area>`, `src/stores` and
  `src/composables/apis`.
- Texts are in `client/locales/<lang>/` and `admin/src/locales/<lang>/`.

## Plugins

There are seven plugin types: payment, registrar, provisioning, fulfilment, identity, hosted and app. All of them are
loaded at run time from `plugins/` and from the upload folder. The guide for plugin authors is
[`docs/en/developers/write-a-plugin.md`](../../docs/en/developers/write-a-plugin.md).
