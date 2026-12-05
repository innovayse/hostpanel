---
title: Մասնակցություն նախագծին
description: "Ինչպես մասնակցել Hostpanel-ի մշակմանը՝ օգնություն առանց կոդի, միջավայրի կարգավորում, ճյուղեր, կոդի ստանդարտներ, կոմիթների հաղորդագրություններ, pull request-ներ և փաստաթղթերի կայքը։"
keywords: "մասնակցություն, pull request, develop ճյուղ, conventional commits, կոդի ստանդարտներ, hostpanel"
---

# Մասնակցություն նախագծին {#contributing}

Hostpanel-ը ստեղծում է փոքր թիմ, և յուրաքանչյուր issue, ուղղում, թարգմանություն և ռևյու կարևոր է։ Այս էջը համառոտ ներկայացնում է ռեպոզիտորիայի [CONTRIBUTING.md](https://github.com/innovayse/hostpanel/blob/develop/CONTRIBUTING.md) ֆայլը․ եթե դրանք տարբերվում են, ճիշտը ռեպոզիտորիայի ֆայլն է։

Ներդրում կատարելով՝ համաձայնում եք, որ այն տարածվում է [AGPL-3.0-or-later](https://github.com/innovayse/hostpanel/blob/develop/LICENSE) լիցենզիայով, ինչպես ամբողջ նախագիծը։ Բոլոր մասնակիցները հետևում են [Վարքագծի կանոնագրքին](https://github.com/innovayse/hostpanel/blob/develop/CODE_OF_CONDUCT.md)։

## Ինչպես օգնել առանց կոդի {#ways-to-help-without-code}

- **Հաղորդեք սխալի մասին կամ առաջարկեք ֆունկցիա** [issue ձևերի](https://github.com/innovayse/hostpanel/issues/new/choose) միջոցով։ Սխալի հաշվետվության մեջ պետք են վերարտադրման քայլերը, սպասվող և փաստացի վարքագիծը և ձեր միջավայրը։
- **Թարգմանեք**․ ադմինի վահանակի տողերը գտնվում են `admin/src/locales/<lang>/<area>.json`-ում, հաճախորդի պորտալինը՝ `client/locales/<lang>/`-ում։ Տե՛ս [Hostpanel-ի թարգմանություն](/hy/developers/translating) և [Նոր լեզվի ավելացում](/hy/developers/add-language)։
- **Բարելավեք փաստաթղթերը**․ եթե էջը ձեզ շփոթեցրել է, այն կշփոթեցնի նաև հաջորդ ընթերցողին։ Տե՛ս ստորև՝ [Փաստաթղթերի կայքը](#documentation-site)։
- **Պատասխանեք հարցերին** [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions)-ում։

## Ձեր առաջին ներդրումը կոդում {#your-first-code-contribution}

1. Ընտրեք `good first issue` կամ `help wanted` պիտակով issue և մեկնաբանություն գրեք, որ վերցնում եք այն։
2. Ֆորք արեք ռեպոզիտորիան և ճյուղ ստեղծեք **`develop`**-ից, ոչ թե `main`-ից։
3. Կատարեք փոփոխությունը, գործարկեք թեստերը և բացեք pull request **դեպի `develop`**։

Սխալի ուղղումից մեծ ամեն ինչի համար, օրինակ՝ նոր վճարային շլյուզ, ռեգիստրատոր կամ կառավարման վահանակ, նախ բացեք issue, որպեսզի մոտեցումը համաձայնեցվի մինչև կոդի վրա ժամանակ ծախսելը։ Դրանց մեծ մասը պլագիններ են, տե՛ս [Պլագինի ստեղծում](/hy/developers/write-a-plugin)։

## Միջավայրի կարգավորում {#development-setup}

Գործարկեք մշակման ստեկը, ինչպես նկարագրված է [Գործարկեք Hostpanel-ը տեղային](/hy/developers/local-dev) էջում։ Կլոնը հավաքվում և աշխատում է `AUTH_MODE=local`-ով, թոքեն կամ հաշիվ պետք չէ։

Պլագինների SDK-ն `backend/src/Hostpanel.Sdk`-ում [innovayse/hostpanel-sdk](https://github.com/innovayse/hostpanel-sdk) ռեպոզիտորիայի git ենթամոդուլն է։ Կլոնավորեք `git clone --recurse-submodules`-ով կամ գործարկեք `git submodule update --init` սովորական կլոնից հետո և յուրաքանչյուր pull-ից հետո, որը տեղաշարժում է ենթամոդուլը։ SDK-ի փոփոխությունը pull request է այդ ռեպոզիտորիայում․ եթե հոսթը նույնպես պետք է աջակցի դրան, այստեղ բացեք համապատասխան pull request, որը տեղաշարժում է ենթամոդուլը, և յուրաքանչյուր pull request-ում նշեք մյուսը։

Քանի դեռ մշակման ստեկը աշխատում է, բեքենդի թեստերը գործարկեք API կոնտեյների **ներսում**․

```bash
docker compose -f docker/docker-compose.shared.yml -f docker/docker-compose.dev.yml exec hostpanel-api dotnet test tests/Innovayse.Hostpanel.Integration.Tests
```

Հոսթում նույն ծառի վրա `dotnet test` կամ `dotnet restore` գործարկելը գրում է յուրաքանչյուր նախագծի `obj/` թղթապանակում, որին հետևում է կոնտեյների `dotnet watch`-ը, և API-ն կանգնում է վերահավաքման ընթացքում։ Բոլոր ստուգումները նշված են [Թեստեր և ստուգումներ](/hy/developers/tests) էջում։

## Ճյուղեր և pull request-ներ {#branches-and-pull-requests}

1. Ստեղծեք ճյուղ `develop`-ից՝ `feat/<name>` ֆունկցիայի համար, `fix/<name>` ուղղման համար։
2. Հետևեք ստորև նշված կոդի ստանդարտներին։
3. Push արեք և բացեք pull request դեպի `develop`։ `main`-ը ընդունում է միաձուլումներ միայն `develop`-ից և `hotfix/*` ճյուղերից, իսկ մնացածը արգելափակում է CI ստուգումը։
4. Լրացրեք pull request-ի ձևանմուշը և կապեք համապատասխան issue-ն։

Ուղարկելուց առաջ համոզվեք, որ՝

- կոդը համապատասխանում է ոճի կանոններին,
- բեքենդի փոփոխությունների համար գործարկված է `dotnet format`-ը,
- չկան կոդում գրված գաղտնիքներ, մուտքի տվյալներ կամ միջավայրից կախված արժեքներ,
- յուրաքանչյուր նոր C# անդամ ունի XML փաստաթղթեր, իսկ յուրաքանչյուր նոր արտահանվող TypeScript կամ Vue ֆունկցիա՝ JSDoc,
- նկարագրությունը բացատրում է, թե ինչ է փոխվել և ինչու։

## Կոդի ստանդարտներ {#code-standards}

Կանոնները գտնվում են ռեպոզիտորիայի `rules/` թղթապանակում։

**Բեքենդ (C#)**

- Շերտերի խիստ սահմաններ՝ ըստ `rules/clean-architecture.md`-ի, տե՛ս [Ճարտարապետության ակնարկ](/hy/developers/architecture)։
- C# 12 կամ ավելի նոր, առաջնային կոնստրուկտորներ և record-ներ (`rules/csharp-style.md`)։
- XML մեկնաբանություններ յուրաքանչյուր անդամի վրա, ներառյալ private-ները (`rules/xml-docs.md`)։
- `dotnet format` կոմիթից առաջ (`rules/dotnet-format.md`)։
- Բարակ կոնտրոլերներ․ դրանք միայն հարցումը փոխանցում են Wolverine ավտոբուսին և բիզնես տրամաբանություն չունեն։

**Ֆրոնտենդ (Vue և TypeScript)**

- Միայն Vue 3 Composition API՝ `<script setup lang="ts">`-ով, առանց Options API-ի։
- JSDoc յուրաքանչյուր արտահանվող ֆունկցիայի, composable-ի, store-ի և տիպի վրա (`rules/jsdoc.md`)։
- Ոչ մի `any` տիպ։
- API-ի բոլոր կանչերը՝ composable-ի միջոցով, երբեք `$fetch` անմիջապես կոմպոնենտում։
- Միայն Tailwind CSS, առանց inline ոճերի։

## Կոմիթների հաղորդագրություններ {#commit-messages}

Օգտագործեք [Conventional Commits](https://www.conventionalcommits.org/)։ Տիպերն են `feat`, `fix`, `docs`, `chore`, `refactor`, `test` և `ci`․

```
feat: add payment gateway plugin
fix: correct invoice total calculation on item removal
docs: update Quick Start setup steps
```

## Փաստաթղթերի կայքը {#documentation-site}

Փաստաթղթերը VitePress կայք են `docs/`-ում։ Անգլերեն էջերը `docs/en/`-ում են, ռուսերեն և հայերեն թարգմանությունները՝ `docs/ru/`-ում և `docs/hy/`-ում, տե՛ս [Փաստաթղթերի թարգմանություն](/hy/developers/translating-docs)։ Նոր էջին նաև պետք է գրառում կողային մենյուում (`docs/.vitepress/i18n/sidebar.json`) և վերնագիր նույն թղթապանակի `en.json`, `ru.json` և `hy.json` ֆայլերում․ բիլդը ձախողվում է մենյուում գրառում չունեցող էջի և կոտրված հղման դեպքում։

`docs/`-ում `npm run dev`-ը գործարկում է տեղային նախադիտումը, `npm run build`-ը հավաքում է կայքը, իսկ `npm test`-ը գործարկում է դրա թեստերը։

## Փաստաթղթերի կայքի կարգավորումներ {#documentation-site-settings}

Փաստաթղթերի կայքը (VitePress, `docs/` թղթապանակում) բիլդի ժամանակ կարդում է երկու ըստ ցանկության միջավայրի փոփոխական։ Երկուսն էլ ունեն լռելյայն արժեքներ հանրային փաստաթղթերի կայքի համար, ուստի մասնակիցների մեծ մասը ոչինչ չի սահմանում։

| Փոփոխական | Լռելյայն | Նշանակություն |
|---|---|---|
| `DOCS_BASE` | `/docs/` | URL ուղին, որի տակ սպասարկվում է կայքը, սկզբի և վերջի շեղ գծով։ Օգտագործվում է նաև favicon հղման համար։ Սեփական դոմենի դեպքում օգտագործեք `/`։ |
| `DOCS_SITE_URL` | `https://hostpanel.innovayse.com/docs` | Հանրային origin-ը՝ base ուղով, առանց վերջի շեղ գծի։ Օգտագործվում է canonical հղումների, սոցիալական նախադիտման պատկերների URL-ների և կայքի քարտեզի համար (`sitemap.xml` base ուղու տակ)։ Պահեք այն `DOCS_BASE`-ի հետ համաձայնեցված։ |

Օրինակ, սեփական դոմենի արմատից սպասարկվող օրինակ հավաքելու համար.

```bash
DOCS_BASE=/ DOCS_SITE_URL=https://docs.example.org npm run build
```

## Հարցեր և անվտանգություն {#questions-and-security}

Հարցեր տվեք [GitHub Discussions](https://github.com/innovayse/hostpanel/discussions)-ում։ Անվտանգության խնդրի մասին հաղորդեք, ինչպես նկարագրված է [SECURITY.md](https://github.com/innovayse/hostpanel/blob/develop/SECURITY.md)-ում, ոչ թե հանրային issue-ում։
