---
title: Участие в разработке
description: "Как участвовать в разработке Hostpanel: помощь без кода, настройка окружения, ветки, стандарты кода, сообщения коммитов, pull request'ы и сайт документации."
keywords: "участие в разработке, pull request, ветка develop, conventional commits, стандарты кода, hostpanel"
---

# Участие в разработке {#contributing}

Hostpanel делает небольшая команда, и каждый issue, исправление, перевод и ревью имеют значение. Эта страница кратко пересказывает [CONTRIBUTING.md](https://github.com/innovayse/hostpanel/blob/develop/CONTRIBUTING.md) из репозитория; если они расходятся, верен файл в репозитории.

Отправляя вклад, вы соглашаетесь, что он распространяется по лицензии [AGPL-3.0-or-later](https://github.com/innovayse/hostpanel/blob/develop/LICENSE), как и весь проект. Все участники следуют [Кодексу поведения](https://github.com/innovayse/hostpanel/blob/develop/CODE_OF_CONDUCT.md).

## Как помочь без кода {#ways-to-help-without-code}

- **Сообщите об ошибке или предложите функцию** через [формы issue](https://github.com/innovayse/hostpanel/issues/new/choose). В отчёте об ошибке нужны шаги воспроизведения, ожидаемое и фактическое поведение и ваше окружение.
- **Переводите**: строки панели администратора лежат в `admin/src/locales/<lang>/<area>.json`, строки клиентского портала — в `client/locales/<lang>/`. См. [Перевод Hostpanel](/ru/developers/translating) и [Добавление нового языка](/ru/developers/add-language).
- **Улучшайте документацию**: если страница сбила вас с толку, она собьёт и следующего читателя. См. [Сайт документации](#documentation-site) ниже.
- **Отвечайте на вопросы** в [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions).

## Первый вклад в код {#your-first-code-contribution}

1. Выберите issue с меткой `good first issue` или `help wanted` и напишите комментарий, что берёте его.
2. Сделайте форк репозитория и создайте ветку от **`develop`**, а не от `main`.
3. Внесите изменение, запустите тесты и откройте pull request **в `develop`**.

Для всего, что больше исправления ошибки, например нового платёжного шлюза, регистратора или панели управления, сначала откройте issue, чтобы согласовать подход до того, как тратить время на код. Чаще всего это плагины, см. [Написание плагина](/ru/developers/write-a-plugin).

## Настройка окружения {#development-setup}

Запустите стек разработки, как описано в разделе [Локальный запуск Hostpanel](/ru/developers/local-dev). Клон собирается и работает с `AUTH_MODE=local`, никакие токены и аккаунты не нужны.

SDK плагинов в `backend/src/Hostpanel.Sdk` — git-подмодуль репозитория [innovayse/hostpanel-sdk](https://github.com/innovayse/hostpanel-sdk). Клонируйте с `git clone --recurse-submodules` или выполните `git submodule update --init` после обычного клонирования и после каждого pull, который сдвигает подмодуль. Изменение самого SDK — это pull request в том репозитории; если хост тоже должен его поддержать, откройте здесь парный pull request, который сдвигает подмодуль, и упомяните каждый pull request в другом.

Пока стек разработки запущен, запускайте тесты бэкенда **внутри** контейнера API:

```bash
docker compose -f docker/docker-compose.shared.yml -f docker/docker-compose.dev.yml exec hostpanel-api dotnet test tests/Innovayse.Hostpanel.Integration.Tests
```

`dotnet test` или `dotnet restore` на хосте по тому же дереву пишут в папку `obj/` каждого проекта, которую опрашивает `dotnet watch` в контейнере, и API останавливается на время пересборки. Все проверки перечислены в разделе [Тесты и проверки](/ru/developers/tests).

## Ветки и pull request'ы {#branches-and-pull-requests}

1. Создайте ветку от `develop`: `feat/<name>` для функции, `fix/<name>` для исправления.
2. Следуйте стандартам кода ниже.
3. Запушьте ветку и откройте pull request в `develop`. В `main` принимаются слияния только из `develop` и веток `hotfix/*`, остальное блокирует проверка CI.
4. Заполните шаблон pull request'а и свяжите его с issue.

Перед отправкой убедитесь, что:

- код соответствует правилам стиля;
- для изменений бэкенда выполнен `dotnet format`;
- нет захардкоженных секретов, учётных данных и значений, зависящих от окружения;
- у каждого нового члена C# есть XML-документация, а у каждой новой экспортируемой функции TypeScript или Vue — JSDoc;
- в описании сказано, что изменилось и почему.

## Стандарты кода {#code-standards}

Правила лежат в папке `rules/` репозитория.

**Бэкенд (C#)**

- Строгие границы слоёв по `rules/clean-architecture.md`, см. [Обзор архитектуры](/ru/developers/architecture).
- C# 12 или новее, первичные конструкторы и записи (`rules/csharp-style.md`).
- XML-комментарии у каждого члена, включая приватные (`rules/xml-docs.md`).
- `dotnet format` перед коммитом (`rules/dotnet-format.md`).
- Тонкие контроллеры: они только передают запрос в шину Wolverine и не содержат бизнес-логики.

**Фронтенд (Vue и TypeScript)**

- Только Vue 3 Composition API с `<script setup lang="ts">`, без Options API.
- JSDoc у каждой экспортируемой функции, composable, store и типа (`rules/jsdoc.md`).
- Никаких типов `any`.
- Все вызовы API — через composable, никогда не `$fetch` прямо в компоненте.
- Только Tailwind CSS, без инлайн-стилей.

## Сообщения коммитов {#commit-messages}

Используйте [Conventional Commits](https://www.conventionalcommits.org/). Типы: `feat`, `fix`, `docs`, `chore`, `refactor`, `test` и `ci`:

```
feat: add payment gateway plugin
fix: correct invoice total calculation on item removal
docs: update Quick Start setup steps
```

## Сайт документации {#documentation-site}

Документация — это сайт VitePress в `docs/`. Английские страницы лежат в `docs/en/`, русский и армянский переводы — в `docs/ru/` и `docs/hy/`, см. [Перевод документации](/ru/developers/translating-docs). Новой странице также нужна запись в боковом меню (`docs/.vitepress/i18n/sidebar.json`) и заголовок в `en.json`, `ru.json` и `hy.json` в той же папке; сборка падает на странице без записи в меню и на битой ссылке.

В `docs/` команда `npm run dev` запускает локальный предпросмотр, `npm run build` собирает сайт, а `npm test` запускает его тесты.

## Настройки сайта документации {#documentation-site-settings}

Сайт документации (VitePress, в `docs/`) при сборке читает две необязательные переменные окружения. У обеих есть значения по умолчанию для публичного сайта документации, поэтому большинству участников ничего задавать не нужно.

| Переменная | Значение по умолчанию | Назначение |
|---|---|---|
| `DOCS_BASE` | `/docs/` | URL-путь, по которому отдаётся сайт, с начальным и конечным слешем. Также используется в ссылке на favicon. На собственном домене укажите `/`. |
| `DOCS_SITE_URL` | `https://hostpanel.innovayse.com/docs` | Публичный origin вместе с базовым путём, без конечного слеша. Используется в канонических ссылках, в URL изображений для предпросмотра в соцсетях и в карте сайта (`sitemap.xml` по базовому пути). Держите значение согласованным с `DOCS_BASE`. |

Например, чтобы собрать копию, которая отдаётся с корня вашего домена:

```bash
DOCS_BASE=/ DOCS_SITE_URL=https://docs.example.org npm run build
```

## Вопросы и безопасность {#questions-and-security}

Задавайте вопросы в [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions). О проблеме безопасности сообщайте так, как описано в [SECURITY.md](https://github.com/innovayse/hostpanel/blob/develop/SECURITY.md), а не в публичном issue.
