---
title: Պլագինի ստեղծում
description: "Ստեղծեք Hostpanel պլագին որպես .NET դասերի գրադարան SDK-ի վրա՝ վճարային և պրովիժնինգի պլագիններ, plugin.json մանիֆեստ, փաթեթավորում և թեստեր։"
keywords: "write plugin, hostpanel sdk, payment plugin, provisioning plugin, plugin manifest"
---

# Պլագինի ստեղծում {#write-a-plugin}

Պլագինը .NET դասերի գրադարան է, որը կապվում է Hostpanel SDK-ին և ավելացնում է վճարային համակարգ, պրովիժնինգի մոդուլ, դոմենների գրանցող կամ այլ հնարավորություն։ Պլագինը երբեք չի կապվում անմիջապես Hostpanel-ի հիմնական հավելվածին, այլ միայն SDK-ին։

## Սկսելուց առաջ {#before-you-start}

SDK նախագիծը գտնվում է պահոցի `backend/src/Hostpanel.Sdk` ուղում։ Կապեք այն ձեր դասերի գրադարանին կամ անմիջապես կապեք պատրաստի `Hostpanel.Sdk.dll`-ը։ Այս ուղեցույցը գրված է Hostpanel.Sdk 3.18.0-ի համար, այն տարբերակի, որը տրամադրում է այս թողարկումը։ Կառուցեք պլագինը 3.x տարբերակով, որը սերվերի տարբերակից նոր չէ. ավելի հին SDK մաժոր տարբերակով կառուցված փաթեթը մերժվում է `PLUGIN_SDK_ASSEMBLY_OUTDATED` սխալով, իսկ փաթեթը, որի `sdkPackageVersion`-ը սերվերի SDK-ից նոր է, մերժվում է `PLUGIN_SDK_NEWER_THAN_HOST` սխալով։ SDK-ի պահոցը հրապարակում է նաև երկրորդ փաթեթ՝ `Hostpanel.Sdk.Packaging`, որի տարբերակը համընկնում է SDK-ի տարբերակին (3.18.0)։ Այն պարունակում է այն ստուգումները, որոնք սերվերը կատարում է փաթեթի վրա, ուստի դրանք կարող եք գործարկել սեփական կառուցման վրա՝ մինչև վերբեռնելը։ Այդ ստուգումներն են՝ ստորագրության ձևաչափն ու ստուգումը, պլագինի նույնականացուցիչի և տարբերակի կանոնները, վերապահված assembly անունները, արխիվի սահմանաչափերն ու ուղիների ստուգումը, պատկերակի ստուգումը և մանիֆեստի կառուցվածքային կանոնները։ Կապեք այն միայն ձեր կառուցման կամ թողարկման գործիքներից, երբեք հենց պլագինի assembly-ից։ [պլագինների մարքեթփլեյսում](https://plugins-hostpanel.innovayse.com) հրապարակված պլագինները, յուրաքանչյուրը `hostpanel-<name>` անունով առանձին պահոցում, հղումային իրականացումներ են. կարդացեք դրանց կոդը՝ նախքան սեփականը գրելը։

### Անվանեք նախագիծը {#name-the-project}

Պլագինի նախագիծն անվանեք `<Company>.Hostpanel.Plugins.<Name>`՝ ըստ .NET պլագինների `<Company>.<Product>.<Type>.<Name>` պայմանավորվածության (ինչպես `Serilog.Sinks.Console`-ում)։ Նախագիծը, նրա թղթապանակը, assembly-ն և արմատային namespace-ը կրում են այդ անունը, իսկ թեստերի նախագիծը ավելացնում է `.Tests`։ Innovayse-ի սեփական պլագինները կոչվում են `Innovayse.Hostpanel.Plugins.<Name>`, թեստերը՝ `Innovayse.Hostpanel.Plugins.<Name>.Tests`, և յուրաքանչյուրը գտնվում է `hostpanel-<name>` անունով առանձին պահոցում։

`plugin.json`-ի պլագինի `id`-ն անվան մաս չէ և երբեք չի փոխվում նախագծի վերանվանման ժամանակ. սերվերը պլագինի պահված կարգավորումներն ու տվյալները կապում է հենց այս `id`-ի հետ։

## Պլագինների տեսակները {#plugin-types}

`PluginType` թվարկումը սահմանում է, թե ինչ կարող է լինել պլագինը։

| Տեսակ | Արժեք | Քննարկվում է այս ուղեցույցում |
|------|-------|-----------------------|
| `Provisioning` | 0 | Այո, տես ստորև |
| `Payment` | 1 | Այո, տես ստորև |
| `Registrar` | 2 | Այո. տես «Գրանցողի պլագիններ» |
| `Identity` | 3 | Միայն թվարկված է |
| `Fulfilment` | 4 | Միայն թվարկված է |
| `Hosted` | 5 | Միայն թվարկված է |
| `App` | 6 | Միայն թվարկված է |

## Վճարային պլագին {#a-payment-plugin}

Ժառանգեք `PaymentGatewayBase`-ը և իրականացրեք `IPaymentPlugin`-ը `Hostpanel.Sdk.Plugins.Payment`-ից։

### Պարտադիր անդամներ {#required-members}

| Անդամ | Նկարագրություն |
|--------|-------------|
| `string CurrencyCode` | ISO 4217 թվային արժույթի կոդը, որով այս վճարային համակարգը հաշվարկներ է կատարում (օրինակ՝ `"840"` USD-ի համար, `"051"` AMD-ի համար) |
| `Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)` | Սկսել վճարման սեսիա և վերադարձնել վերահասցեավորման URL |
| `Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)` | Հարցնել վճարային համակարգին ընթացիկ վիճակը |
| `Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)` | Կատարել վերադարձ և վերադարձնել վճարային համակարգի վերադարձի հղումը |

### Տեսակներ {#types}

**`PaymentInstruction`** հատկություններ՝ `OrderNumber`, `AmountMinor`, `ReturnUrl`, `Description`, `Language`, `SavePaymentMethod` (SDK 3.5.0 կամ ավելի նոր, լռելյայն `false`)։

**`PaymentSession`** հատկություններ՝ `GatewayOrderId`, `RedirectUrl`, `FormPost` և `Kind` (`PaymentSessionKind`․ SDK 3.7.0 կամ ավելի նոր, լռելյայն՝ `Redirect`)։ Տե՛ս [Սեսիայի տեսակի ընտրություն](#session-kinds)։

**`GatewayPaymentStatus`** հատկություններ՝ `State` (`GatewayPaymentState`), `TransactionId`, `RawStatus`, `AmountMinor`, `Currency` (ISO 4217 թվային), `SavedMethod` (SDK 3.5.0 կամ ավելի նոր, լռելյայն `null`)։

`AcceptsCurrency(string currencyNumeric)`-ն ունի լռելյայն իրականացում, որը համեմատում է արժեքը `CurrencyCode`-ի հետ. վերասահմանեք այն միայն այն դեպքում, երբ վճարային համակարգը ընդունում է իր հաշվարկային արժույթից տարբեր արժույթներ։

**`GatewayPaymentState`** թվարկում՝ `Pending` (0), `Paid` (1), `Declined` (2), `Reversed` (3)։ Վերադարձրեք `Reversed` միայն այն դեպքում, երբ դարպասն ինքը հայտնում է, որ վճարված նշված վճարումը հետ է վերցվել (ձախողվել է հաստատումից հետո կամ վճարողը վիճարկել է այն)․ վերադարձը, չեղարկումը կամ անհայտ սեսիան մնում են `Declined`։ Այն վճարման համար, որը հոսթը չի գրանցել, `Reversed`-ը կարդացվում է որպես `Declined`։

### Սեսիայի տեսակի ընտրություն {#session-kinds}

`CreatePaymentAsync`-ը վերադարձնում է `PaymentSession`, և սեսիան պատկանում է հենց մեկ `PaymentSessionKind`-ի (ձևի ուղարկման և բրաուզերում քայլի համար պետք է SDK 3.7.0 կամ ավելի նոր).

| Տեսակ | Երբ | Ինչ է լրացնում պլագինը | Ինչ է անում հոսթը |
|-------|-----|------------------------|-------------------|
| `Redirect` | վճարային համակարգն ունի տեղադրված էջ, որը բացվում է սովորական GET-ով (լռելյայն) | `RedirectUrl` | վճարողին ուղարկում է հասցեով, կարգավիճակը կարդում է, երբ վճարողը վերադառնում է |
| `FormPost` | տեղադրված էջը բացվում է POST-ով, որը կրում է թոքեն կամ այլ դաշտեր | `FormPost` (հասցե և դաշտեր) | կառուցում է ձևը և ուղարկում է վճարողի փոխարեն |
| `BrowserStep` | վճարողը բրաուզերում անցնում է քայլ (քարտի դաշտ, որը տալիս է nonce), նախքան վճարումը կարող է գանձվել | `RedirectUrl` (քայլի էջը) և `Kind` | վճարողին ուղարկում է էջ, սպասում է վերադարձի հարցմանը, նրա պարամետրերը փոխանցում է պլագինին և միայն դրանից հետո կարդում է կարգավիճակը |

Ընտրեք վերահասցեավորումը, երբ վճարային համակարգն այն առաջարկում է։ **Ձևի ուղարկման** դեպքում պլագինը միայն նկարագրում է ձևը․ հոսթը կիրառում է `PaymentFormPost`-ի և `PaymentFormPostLimits`-ի կանոնները (բացարձակ `https` հասցե՝ առանց օգտատիրոջ տվյալների և տողադարձերի, առավելագույնը 64 դաշտ, անունները՝ մինչև 128, արժեքները՝ մինչև 8192 նիշ, հասցեն՝ մինչև 2048), կառուցում է ձևը՝ անուններն ու արժեքները դնելով որպես հատկություններ, ոչ թե մարկափ, և ուղարկում է այն։ Կանոնը խախտող ձևը համարվում է ձախողված վճարում․ հաշվի վրա ոչինչ չի պահվում, և եթե պլագինը իրականացնում է `IPaymentCancelPlugin`, նոր գրանցված պատվերը չեղարկվում է։

### Վճարման ավարտը վերադարձի հարցումից {#payment-return}

Պլագինը, որը պատասխանում է `BrowserStep`-ով կամ որին պետք է արժեք, որը վերադարձի պահին կա միայն վճարողի բրաուզերի մոտ (վճարողի նույնացուցիչ վերադարձի հասցեում), իրականացնում է `IPaymentReturnPlugin`-ը `IPaymentPlugin`-ի կողքին և `capabilities`-ում նշում է `paymentReturn`։ `BrowserStep` սեսիան առանց այդ ինտերֆեյսի պլագինից համարվում է ձախողված վճարում։

Վճարողը վերադառնում է վահանակի արդյունքի էջ, որը հոսթին է ուղարկում վերադարձի հարցման մնացած query պարամետրերը։ Հետո հոսթը կանչում է `CompleteAsync(gatewayOrderId, returnParameters, ct)`, իսկ դրանից հետո՝ `GetStatusAsync`․ վճարողին ինչ ասելը որոշում է կարգավիճակը, ոչ թե `CompleteAsync`-ի վերադարձրած արժեքը։ Հոսթն ընտրում է, թե որ անունները կհասնեն պլագինին, և պահպանում է `PaymentReturnLimits`-ը․ անունները համեմատվում են ordinal կերպով, կրկնվող անվան դեպքում հաղթում է առաջին արժեքը, իսկ 32-ից ավելի պարամետրով, 64 նիշից երկար անունով կամ 2048 նիշից երկար արժեքով հավաքածուն մերժվում է 400 կոդով՝ պլագինը կանչելուց առաջ, ուստի պլագինը երբեք չի տեսնում հավաքածուի մասը։ Մուտքի տվյալները, cookie-ները և վերնագրերը երբեք չեն փոխանցվում։ Արժեքները գալիս են վճարողի բրաուզերից, ուստի ստուգեք դրանք վճարային համակարգի մոտ և երբեք մի վստահեք դրանց գումարի կամ պատվերի հարցում։ Երթուղին, որին արդյունքի էջը դրանք ուղարկում է պատվերի համար (`POST /api/orders/{id}/gateway-payment/complete`), անանուն է, քանի որ հյուրի պատվիրումը մուտք չունի․ այն պաշտպանում է միայն պատվերի վճարային թոքենը, և ով այն ունի, կարող է ուղարկել ցանկացած անուն և արժեք։ Ուստի պլագինը պարտավոր է ստուգել վճարային համակարգի մոտ յուրաքանչյուր արժեք, որով գործում է, և ստացվածը համարել միայն պնդում։ `CompleteAsync`-ը կրկին կանչվում է, երբ վճարողը վերադառնում է երկու անգամ, ուստի այն պետք է լինի իդեմպոտենտ։ Արդեն վճարված հաշվի համար այն չի կանչվում, ինչպես և համադրման առաջադրանքը, որը միայն կարդում է կարգավիճակը։ Եթե պլագինը բացառություն է նետում, կարգավիճակը չի կարդացվում, և վճարողին ասվում է, որ վճարային համակարգը անհասանելի է․ համադրման առաջադրանքը հետո կփակի վճարումը, եթե համակարգը այն ընդունել էր։

### Վճարողի եղանակի պահպանումը վճարման հետ {#save-payment-method}

Վճարային պլագինը, որն իրականացնում է `IStoredCredentialPlugin`-ը և հայտարարում է `storedCredentials` հնարավորությունը,
կարող է պահպանել այն եղանակը, որով հաճախորդը վճարում է, որպեսզի հոսթը հետագայում կարողանա գանձել դրանից։ Պահանջվում է
SDK 3.5.0 կամ ավելի նոր։

Պատվերի ձևակերպումը ցույց է տալիս այդպիսի պլագինը՝ `supportsStoredCredentials`-ը `true`, և մուտք գործած հաճախորդին
առաջարկում է քարտը պահպանելու նշիչ՝ համաձայնության տեքստով։ Երբ հաճախորդը նշում է այն, հոսթը նախ համոզվում է, որ
վճարային համակարգի հաճախորդը գոյություն ունի (`EnsureCustomerAsync`), հետո գրանցում է վճարումը
`PaymentInstruction.SavePaymentMethod`-ը `true` արժեքով և գրանցում է հաճախորդի համաձայնությունն այդ վճարման համար՝
տեքստի տարբերակի, հարցման հասցեի և բրաուզերի հետ միասին։ Պլագինը վճարման հետ ուղարկում է վճարային համակարգի սեփական
«պահպանել այս եղանակը» հարցումը։

Երբ `GetStatusAsync`-ը վճարումը կարդում է որպես `Paid`, այն վերադարձնում է պահպանված եղանակը
`GatewayPaymentStatus.SavedMethod`-ում։ Սա նույն `SavedMethod`-ն է, որը վերադարձնում է `ListMethodsAsync`-ը, ուստի եղանակը
հետագայում գանձվում է նույն կերպ։ Հոսթը կապում է այն այդ վճարման համաձայնությանը հաշիվը փակող նույն պահպանման մեջ, և
եղանակը հայտնվում է հաճախորդի պահպանված եղանակների մեջ։

- Վերադարձրեք `SavedMethod` միայն `Paid` վիճակում և միևնույն եղանակը նույն վճարման ամեն ընթերցման ժամանակ։
- Դրոշը չաջակցող պլագինը անտեսում է այն և եղանակ չի վերադարձնում։ Հոսթն այդ դեպքը համարում է «չպահպանված», ոչ թե վճարման սխալ։
- Եղանակը պահպանելու խնդրանք կարող է անել հաշվի մուտք գործած հաճախորդը, իսկ հաշվին կապված օգտվողը՝ միայն հաշիվները տեսնելու և վճարելու իրավունքով։ Հյուրի պատվերը վճարվում է առաջվա պես, առանց այդ հնարավորության։
- Պահպանված եղանակը վերադարձրեք նաև այդ հաճախորդի համար `ListMethodsAsync`-ից. հոսթը ապրանքանիշը, վերջին չորս թվանշանները և ժամկետը վերցնում է այդ ցանկից, իսկ կապված եղանակը, որը ցանկում չկա, ցույց է տալիս որպես անհասանելի։

### Կարգավորումների ընթերցում {#reading-settings}

Կարգավորումը կարդալու համար կանչեք `GetConfig(key)` (`PaymentGatewayBase`-ից)։ Կարգավորումները հավելվածի կոնֆիգուրացիայում պահվում են որպես `integration:{pluginId}:{key}` և գրվում են ադմինի վահանակի Ինտեգրացիաներ էջից։

```csharp
public string? GetBaseUrl() => GetConfig("gateway_url");
```

`plugin.json`-ում `default` ունեցող կարգավորումը կարդացվում է որպես այդ արժեքը, քանի դեռ ադմինիստրատորը չի պահպանել իրենը, և պահպանված դատարկ արժեքը նույնպես վերադառնում է դրան։ Լռելյայն արժեքը նաև բավարարում է `required`-ը, և ադմինիստրատորի ձևը այն ցույց է տալիս դաշտում։ Գաղտնի կարգավորման լռելյայն արժեքը երբեք չի ուղարկվում վահանակին։

### Վերահասցեավորումները պլագինի HTTP կլիենտում {#http-redirects}

Հոսթը չի հետևում վերահասցեավորումներին այն ոչ մի HTTP կլիենտում, որ տալիս է պլագինին՝ ո՛չ պլագինի նույնացուցչով անվանված կլիենտում, ո՛չ ֆաբրիկայի անանուն կլիենտում։ 3xx պատասխանը պլագինին հասնում է այնպես, ինչպես կա, իր `Location` վերնագրով, որովհետև դրան հետևող կլիենտը պլագինի authorization վերնագիրը, իսկ որոշ մշակիչների դեպքում նաև հարցման մարմինը, կուղարկեր այն հասցեով, որ նշված է պատասխանում։ Որոշեք ինքներդ․ բանալին կամ թոքենը ուղարկեք միայն այն հոսթին, որի համար կառուցել եք հասցեն, իսկ երբ պատասխանը նոր հասցե է նշում, ստուգեք նրա սխեման, հոսթը և պորտը (և որ այն `https` է), նախքան նրան հարցում ուղարկելը, և մուտքի տվյալներով՝ կրկին միայն եթե դրանք նույնն են։ Սա SDK 3.7.0-ի կանոնն է․ `PluginHttpContract.AssertRedirectIsNotFollowedAsync`-ը ստուգում է այն պլագինի սեփական թեստերում։

### Տվյալների պահպանում կանչերի միջև {#keeping-data-between-calls}

`CreatePaymentAsync`, `GetStatusAsync` և `RefundAsync` առանձին կանչեր են, և վճարային համակարգին կարող է մի կանչից մյուսին ինչ-որ բան պետք գալ (պատվերի նույնականացուցիչ, կուրսոր)։ Պլագինի կոնստրուկտորում `IConfiguration`-ի կողքին վերցրեք `IPluginStore`՝

```csharp
public MyGateway(IConfiguration configuration, IPluginStore store) : base(configuration)
{
    _store = store;
}
```

Սերվերը տրամադրում է այն պլագինը ակտիվացնելիս։ Այն ընդհանուր է ամբողջ պլագինի համար. կապված է ձեր պլագինի `id`-ին և ոչ մի հաճախորդի, ունի նույն բանալու կանոններն ու չափի սահմանաչափերը, ինչ `call.Store`-ը, և հեռացվում է պլագինի տվյալների հետ, երբ պլագինը հեռացվում է և նրա տվյալները մաքրվում են։ Այն երբեք չի հասնում մեկ այլ պլագինի արժեքներին կամ որևէ հաճախորդի արժեքներին. մեկ հաճախորդի մասին տվյալները պատկանում են `call.Store`-ին, որը կապված է կանչի հաճախորդին։ Խանութը նույն տվյալներն է, ինչ հաճախորդից դուրս կատարվող ադմինի կանչի պահոցը։

### Օրինակ {#example}

::: code-group

```csharp [MyGateway.cs]
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MyCompany.Hostpanel.Plugins.MyGateway;

public sealed class MyGateway : PaymentGatewayBase, IPaymentPlugin
{
    public MyGateway(string pluginId, IConfiguration configuration, ILogger<MyGateway> logger)
        : base(pluginId, configuration, logger) { }

    public string CurrencyCode => "840"; // USD (ISO 4217 numeric)

    public Task<PaymentSession> CreatePaymentAsync(
        PaymentInstruction instruction, CancellationToken ct)
    {
        var url = GetConfig("gateway_url")
            ?? throw new InvalidOperationException("gateway_url is required");
        // ... call the gateway API and return a redirect URL
        return Task.FromResult(new PaymentSession("order-123", url + "/pay?order=123"));
    }

    public Task<GatewayPaymentStatus> GetStatusAsync(
        string gatewayOrderId, CancellationToken ct)
    {
        // ... query the gateway
        return Task.FromResult(
            new GatewayPaymentStatus(GatewayPaymentState.Paid, gatewayOrderId, "ok", null, null));
    }

    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        // ... call the gateway refund endpoint
        return Task.FromResult("refund-ref-456");
    }
}
```

```json [plugin.json]
{
  "id": "my-gateway",
  "name": "My Gateway",
  "version": "1.0.0",
  "author": "Your Company",
  "description": "Accept payments through My Gateway.",
  "type": "Payment",
  "category": "Payment Gateways",
  "color": "#0369a1",
  "entryPoint": "MyCompany.Hostpanel.Plugins.MyGateway.MyGateway",
  "sdkVersion": "1.0",
  "showInIntegrations": true,
  "integrationsCategory": "Payment Gateways",
  "fields": [
    { "key": "gateway_url", "label": "Gateway URL", "type": "text",   "required": true  },
    { "key": "api_key",     "label": "API Key",     "type": "secret", "required": true  },
    { "key": "mode",        "label": "Mode",        "type": "select", "required": false }
  ]
}
```

```csharp [MyGatewayTests.cs]
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Hostpanel.Sdk.Plugins.Payment;
using Xunit;

public class MyGatewayTests
{
    [Fact]
    public async Task CreatePaymentAsync_ReturnsRedirectUrl()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["integration:my-gateway:gateway_url"] = "https://test.example.com",
                ["integration:my-gateway:api_key"]     = "test-key",
            })
            .Build();

        var gateway = new MyGateway("my-gateway", config, NullLogger<MyGateway>.Instance);
        var instruction = new PaymentInstruction(
            OrderNumber: "1001",
            AmountMinor: 5000,
            ReturnUrl:   "https://panel.example.com/payment/result",
            Description: "Invoice #1001",
            Language:    "en");

        var session = await gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        Assert.False(string.IsNullOrEmpty(session.RedirectUrl));
        Assert.False(string.IsNullOrEmpty(session.GatewayOrderId));
    }
}
```

:::

## Պրովիժնինգի պլագին {#a-provisioning-plugin}

Հոսթինգ-վահանակի համար իրականացրեք `IProvisioningPanelPlugin`-ը `Hostpanel.Sdk.Plugins.Provisioning`-ից (հաշվի մուտքի տվյալներ տալու համար ավելացրեք `IProvisioningPanelLoginPlugin`-ը), հայտարարեք `provisioningPanel` capability-ն և մանիֆեստում թվարկեք վահանակի `serverModules`-ը։ Ինչ է կանչում սերվերը և ինչպես է կարդում յուրաքանչյուր պատասխանը, նկարագրված է [Հոսթինգ-վահանակի պլագիններ](#hosting-panel-plugins) բաժնում. SDK-ի `ProvisioningContract` ստուգումները արժե ներառել ձեր թեստերում։

## Մանիֆեստ (`plugin.json`) {#the-manifest-plugin-json}

Պլագինի յուրաքանչյուր ZIP-ի արմատում պետք է լինի `plugin.json`։

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Եզակի նույնականացուցիչ՝ փոքրատառ լատինական տառեր, թվեր և գծիկներ, առավելագույնը 64 նիշ։ Պետք է անփոփոխ մնա տարբերակների միջև։' },
  { name: 'name', type: 'string', default: '', description: 'Անվանումը, որը ցուցադրվում է Պլագինների կառավարիչում և Ինտեգրացիաներում։' },
  { name: 'version', type: 'string', default: '', description: 'Իմաստային տարբերակի տող, օրինակ՝ 1.0.0։' },
  { name: 'author', type: 'string', default: '', description: 'Հեղինակի անունը, որը ցուցադրվում է պլագինի քարտի վրա։' },
  { name: 'description', type: 'string', default: '', description: 'Մեկ տողանոց նկարագրություն, որը ցուցադրվում է պլագինի քարտի վրա։' },
  { name: 'type', type: 'string', default: '', description: 'Պլագինի տեսակը՝ Payment, Provisioning, Registrar, Identity, Fulfilment, Hosted կամ App։' },
  { name: 'category', type: 'string', default: '', description: 'Կատեգորիա, որով պլագինը խմբավորվում է Պլագինների կառավարիչում։' },
  { name: 'color', type: 'string', default: '', description: 'Պլագինի պատկերակի ֆոնի hex գույնը, օրինակ՝ #0369a1։' },
  { name: 'icon', type: 'string', default: '', description: 'Պլագինի ոչ պարտադիր պատկերը՝ փաթեթի ներսի ուղի դեպի SVG կամ PNG ֆայլ, օրինակ՝ icon.svg կամ assets/icon.png։ Փոքրատառ լատինական տառեր, թվեր, կետ, գծիկ և ընդգծման նշան, առաջ թեքվող շեղ գծեր, առանց սկզբի շեղ գծի, առանց .. հատվածի, ընդլայնումը .svg կամ .png, առավելագույնը 256 ԿիԲ։ Բաց թողեք, որ ցուցադրվի գունավոր բլոկը պլագինի սկզբնատառով։' },
  { name: 'entryPoint', type: 'string', default: '', description: 'Պլագինի ինտերֆեյսն իրականացնող դասի լրիվ անունը։' },
  { name: 'sdkVersion', type: 'string', default: '', description: 'Մանիֆեստի SDK տարբերակը։ Ընդունվող արժեքը 1.0 է։ Assembly-ի SDK մաժորը ստուգվում է առանձին, և ավելի հին մաժորները մերժվում են։' },
  { name: 'sdkPackageVersion', type: 'string', default: '', description: 'Hostpanel.Sdk փաթեթի այն տարբերակը, որով կառուցված է հավելագրիչը։ Այն գրում է Hostpanel.Sdk-ի build քայլը, ձեռքով մի փոխեք։ Հոսթը մերժում է վերբեռնումը կամ ռեեստրից տեղադրումը, եթե արժեքը նոր է հոսթի SDK-ից (PLUGIN_SDK_NEWER_THAN_HOST)։ minHostVersion-ը չի կարող ցածր լինել այդ SDK-ով հոսթի առաջին թողարկումից։' },
  { name: 'showInIntegrations', type: 'boolean', default: 'false', description: 'Երբ true է, պլագինը երևում է որպես քարտ Ինտեգրացիաներ էկրանին։' },
  { name: 'integrationsCategory', type: 'string', default: '', description: 'Կատեգորիայի վերնագիրը, որի տակ քարտը երևում է Ինտեգրացիաներ էկրանին։' },
  { name: 'fields', type: 'array', default: '[]', description: 'Ինտեգրացիայի էջում ցուցադրվող կարգավորումները՝ ըստ հերթականության։' }
]" />

`icon` ֆայլը ստուգվում է պլագինը տեղադրելիս և կրկին՝ բեռնելիս։ `PLUGIN_ICON_INVALID` սխալով մերժվում են՝ փաթեթից դուրս գնացող ուղին, չափի սահմանաչափը գերազանցող ֆայլը, PNG չհանդիսացող `.png`-ը և այն SVG-ն, որը լավ կազմված XML չէ կամ պարունակում է սկրիպտ, `foreignObject`, իրադարձության մշակիչի ատրիբուտ (`onload`, `onclick` և այլն), DOCTYPE կամ պատկերից դուրս գնացող հղում (`#fragment` չհանդիսացող `href`, `#fragment` չհանդիսացող `url(...)`, `@import`)։ Բացակայող ֆայլի դեպքում սխալը `PLUGIN_ICON_MISSING` է։ Ադմինի վահանակը պատկերը ցուցադրում է այնտեղ, որտեղ ցուցադրվում է գունավոր բլոկը. սերվերը մատուցում է այն `GET /api/admin/plugins/{id}/icon` հասցեից՝ `X-Content-Type-Options: nosniff` վերնագրով և քաղաքականությամբ, որը արգելափակում է սկրիպտը և ցանկացած բեռնում։

Վերևի դաշտերը վերաբերում են մանիֆեստի 1-ին տարբերակին։ `manifestVersion` չունեցող մանիֆեստը 1-ին տարբերակն է. սերվերն ընդունում է `1` և `2` և մերժում է ցանկացած այլ արժեք (`PLUGIN_MANIFEST_VERSION_UNKNOWN`)։ `version`-ը պետք է լինի խիստ `major.minor.patch` տարբերակ։ Մանիֆեստի 2-րդ տարբերակը (`"manifestVersion": 2`) ավելացնում է ստորև նշված անդամները։

### Մանիֆեստի v2 անդամներ {#manifest-v2-members}

<SettingTable :settings="[
  { name: 'manifestVersion', type: 'number', default: '1', description: 'Սահմանեք 2՝ ստորև նշված անդամներն օգտագործելու համար։' },
  { name: 'settings', type: 'array', default: '[]', description: 'Տիպավորված կարգավորումներ, որոնք լրացնում է ադմինիստրատորը։ Փոխարինում է fields-ին. երբ settings-ը դատարկ է, սերվերը fields-ը վերածում է settings-ի։' },
  { name: 'capabilities', type: 'string[]', default: '[]', description: 'Ինչ կարող է անել պլագինը, ցուցադրվում է առանց ակտիվացնելու։ Հայտնի անուններ՝ storedCredentials (վճարային պլագին, որը նաև իրականացնում է IStoredCredentialPlugin), paymentReturn (վճարային պլագին, որը նաև իրականացնում է IPaymentReturnPlugin, SDK 3.7.0 կամ ավելի նոր), endpoints (պլագինի դասն իրականացնում է IPluginEndpoints. ցանկացած տեսակի պլագին, որը այն հայտարարում է, ստանում է նույն հաճախորդի և ադմինի երթուղիները, էջերը, մենյուներն ու սլոթերը, ինչ App պլագինը, և իր հանրային հետկանչերը, տես Արտաքին հետկանչեր. App պլագինը մատուցվում է առանց այն հայտարարելու), tax, ինչպես նաև Capabilities բաժնում թվարկված հոսթինգ-վահանակների, վիրտուալ սերվերների և registrar-ների անունները։ Պետք է համընկնի այն ինտերֆեյսների հետ, որոնք դասը իրոք իրականացնում է։' },
  { name: 'hostAccess', type: 'string[]', default: '[]', description: 'Հաճախորդի հոսթինգին հասանելիության տեսակներ, որոնք պլագինը խնդրում է սերվերից։ Հայտնի տեսակներն են՝ ssh, websites, databases և serviceConnection (websites և databases պահանջում են SDK 3.9.0 կամ ավելի նոր, տե՛ս հաճախորդի հոսթինգում կայքերի և տվյալների բազաների բաժինը. serviceConnection-ը պահանջում է SDK 3.11.0 կամ ավելի նոր, տե՛ս հաճախորդի ծառայության սերվերի կապի բաժինը)։ Ադմինի վահանակի Պլագիններ էջը ցույց է տալիս պլագինի հայտարարած յուրաքանչյուրը։ sales տեսակը (SDK 3.24.0, հոսթ 0.23.0) թույլ է տալիս պլագինին վաճառել սեփական ապրանքները, տես «Սեփական ապրանքների վաճառք»։' },
  { name: 'locales', type: 'object', default: '{}', description: 'Տեքստեր՝ ըստ լեզվի կոդի, ապա ըստ բանալու, օրինակ՝ en լեզուն menu.chat բանալիով և Chat տեքստով։ Տեքստի բանալին ունի առնվազն երկու կետով բաժանված մաս, օրինակ՝ menu.chat։ en տեքստերը պետք է սահմանեն մանիֆեստում օգտագործվող բոլոր բանալիները։' },
  { name: 'api', type: 'object', default: '{}', description: 'Երթուղիներ, որոնք սերվերը փոխանցում է պլագինին՝ api.client և api.admin, յուրաքանչյուրը երթուղիների ցանկ։' },
  { name: 'ui', type: 'object', default: '{}', description: 'Ինչ է պլագինը ավելացնում վահանակներին՝ ui.client և ui.admin (մենյուներ և էջեր) և ui.slots (վիջեթներ սերվերի սլոտներում)։' },
  { name: 'sshAgentProfile', type: 'string', default: 'null', description: 'SSH բանալիների գործակալի պրոֆիլի նույնականացուցիչը, որը հոսթինգի վահանակի պլագինը բերում է իր փաթեթում (պահանջվում են SDK 3.15.0 կամ ավելի նոր և provisioningPanel հնարավորությունը), օրինակ՝ examplepanel։ Տես Հոսթինգի վահանակի պլագինի SSH-գործակալի պրոֆիլը։ Նույնականացուցիչը՝ փոքրատառ տառեր և թվեր՝ միացված մեկական գծիկներով, առավելագույնը 32 նիշ. generic-linux-ը պատկանում է սերվերին, և այն չի կարելի նշել։' },
  { name: 'tags', type: 'string[]', default: '[]', description: 'Ոչ պարտադիր հիմնաբառեր, որոնցով պլագինների ռեեստրը օգնում է մարդկանց գտնել պլագինը։ Պահանջում է SDK 3.3.0 կամ ավելի նոր։ Առավելագույնը 10 պիտակ, յուրաքանչյուրը 2-ից 30 փոքրատառ լատինական տառ, թիվ և գծիկ, առանց սկզբի #, և ոչ մի պիտակ երկու անգամ։ Սխալ ցանկը մերժվում է PLUGIN_MANIFEST_TAGS_INVALID սխալով։' },
  { name: 'externalOrigins', type: 'string[]', default: '[]', description: 'Ոչ պարտադիր։ Վեբ origin-ներ (սխեմա, հոսթ և պորտ, օրինակ՝ https://example.com կամ https://*.example.com), որոնց կարող է ուղղել պլագինի տեսքի link բլոկը բացարձակ https հասցեով և որոնք կարող է շրջանակել preview բլոկը (միայն զուտ https origin)։ Բաց թողեք, երբ պլագինը հղվում է միայն տեղադրման վրա տեղակայված կայքերին. տես ստորև՝ ընթերցողի սեփական կայքերի հղումների բաժինը։' },
  { name: 'frameSubdomains', type: 'string[]', default: '[]', description: 'Ոչ պարտադիր։ Հոսթի պիտակներ (օրինակ preview), որոնք preview բլոկը կարող է շրջանակավորել ընթերցողի սեփական կապված ծառայությունների դոմենների տակ. preview-ն example.com-ի կայքի դեպքում թույլատրում է https://preview.example.com։ Պահանջում է SDK 3.21.0 և սերվեր 0.13.0 կամ ավելի նոր։ Առավելագույնը 10, յուրաքանչյուրը մեկ փոքրատառ DNS պիտակ՝ առանց կետի և աստղանիշի, առանց կրկնությունների. սխալ ցանկը մերժվում է PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID-ով։' },
]" />

Պիտակները պարզ հիմնաբառեր են և մանիֆեստում գրվում են այսպես՝

```json
"tags": ["billing", "card-payments", "invoices"]
```

Սերվերը ստուգում է ցանկը պլագինը տեղադրելիս և բեռնելիս՝ նույն կանոնով, որը `Hostpanel.Sdk.Packaging` փաթեթը կիրառում է ձեր կառուցման վրա։ `PLUGIN_MANIFEST_TAGS_INVALID` սխալով մերժվում են՝ 2 նիշից կարճ կամ 30 նիշից երկար պիտակը, մեծատառ, բացատ, սկզբի `#` կամ տառերից, թվերից ու գծիկներից դուրս ցանկացած նիշ պարունակող պիտակը, երկու անգամ նշված պիտակը, ինչպես նաև 10-ից ավելի պիտակները։ `tags` չունեցող մանիֆեստը ընդունելի է։

### Աջակցվող հոսթի տարբերակներ և փոփոխությունների ցանկ {#supported-host-versions-and-changelog}

Այս ոչ պարտադիր դաշտերը թույլատրված են մանիֆեստի ցանկացած տարբերակում։ Պահանջում է SDK 3.4.0 կամ ավելի նոր։

<SettingTable :settings="[
  { name: 'minHostVersion', type: 'string', default: '', description: 'Hostpanel-ի ամենացածր տարբերակը, որի հետ պլագինն աշխատում է, խիստ major.minor.patch ձևով, օրինակ՝ 2.1.0։ Բաց թողեք, եթե ներքևի սահման չկա։' },
  { name: 'maxHostVersion', type: 'string', default: '', description: 'Hostpanel-ի ամենաբարձր տարբերակը, որի հետ պլագինը հաստատ աշխատում է, նույն ձևով և ոչ ցածր minHostVersion-ից։ Բաց թողեք, եթե վերևի սահման չկա։' },
  { name: 'changelog', type: 'string', default: '', description: 'Այս տարբերակի փոփոխությունների կարճ ցանկ՝ Markdown-ով, առավելագույնը 4000 նիշ։ Տողադարձերը պահպանվում են։' }
]" />

```json
"minHostVersion": "2.1.0",
"maxHostVersion": "2.9.0",
"changelog": "Adds refunds.
Fixes the renewal date."
```

Երկու սահմաններն էլ ներառական են և համեմատվում են իմաստային տարբերակների կարգով, ուստի նախնական տարբերակը, օրինակ՝ `2.1.0-rc.1`, ցածր է `2.1.0`-ից։ Վավեր տարբերակ չհանդիսացող սահմանը մերժվում է `PLUGIN_MANIFEST_HOST_VERSION_INVALID` սխալով, `maxHostVersion`-ից բարձր `minHostVersion`-ը՝ `PLUGIN_MANIFEST_HOST_VERSION_RANGE_INVERTED`-ով, իսկ ավելի երկար ցանկը՝ `PLUGIN_MANIFEST_CHANGELOG_TOO_LONG`-ով։

Երբ ադմինիստրատորը փաթեթ է վերբեռնում, ադմինի վահանակը նախ ցույց է տալիս, թե ինչ է այն պահանջում (յուրաքանչյուր `hostAccess` տեսակ և յուրաքանչյուր հնարավորություն՝ բառերով), փոփոխությունների ցանկը և աջակցվող տարբերակները, և տեղադրում է միայն հաստատումից հետո։ Հոսթը միջակայքը համեմատում է իր տարբերակի հետ տեղադրման ցանկացած ճանապարհին՝ վերբեռնում, ռեեստրից տեղադրում և տեղադրված պլագինի թարմացում։ Միջակայքից դուրս տեղադրումը մերժվում է `PLUGIN_HOST_VERSION_OUT_OF_RANGE` (409) սխալով, և ոչինչ չի բացվում կամ հերթագրվում։

Այնտեղ, որտեղ պիտակը, վերնագիրը կամ նկարագրությունը կարող է տեքստ լինել, գրեք կամ `locales`-ի բանալի, կամ պարզ տեքստ։ Բանալու տեսք ունեցող արժեքը (տառեր, թվեր, գծիկներ և ընդգծման նշաններ՝ կետերով բաժանված երկու կամ ավելի մասերով) փնտրվում է `en` տեքստերում և մերժվում է, եթե սահմանված չէ (`PLUGIN_LABEL_KEY_MISSING`)։

`settings`-ի յուրաքանչյուր գրառում՝

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Կարգավորման բանալին, որը կարդացվում է GetConfig(key)-ով։' },
  { name: 'label', type: 'string', default: '', description: 'Կարգավորման համար ցուցադրվող տեքստը։' },
  { name: 'type', type: 'string', default: '', description: 'Մուտքագրման տեսակը՝ Text, Url, Select, Secret, Number, Boolean կամ Textarea։ Secret-ը պահվում է գաղտնագրված և ընթերցման ժամանակ երբեք չի վերադարձվում։' },
  { name: 'required', type: 'boolean', default: 'false', description: 'Երբ true է, կարգավորումը պետք է լրացվի, որպեսզի պլագինը հնարավոր լինի միացնել։' },
  { name: 'description', type: 'string', default: '', description: 'Օգնության տեքստը, որը ցուցադրվում է կարգավորման տակ։' },
  { name: 'default', type: 'string', default: '', description: 'Արժեք, որն օգտագործվում է, քանի դեռ ադմինիստրատորը չի սահմանել իրենը։ Միշտ գրվում է որպես տեքստ, օրինակ՝ 30 կամ true։' },
  { name: 'placeholder', type: 'string', default: '', description: 'Դատարկ դաշտում ցուցադրվող հուշումը։' },
  { name: 'min', type: 'number', default: '', description: 'Number կարգավորման ամենափոքր արժեքը։' },
  { name: 'max', type: 'number', default: '', description: 'Number կարգավորման ամենամեծ արժեքը։' },
  { name: 'options', type: 'array', default: '[]', description: 'Select կարգավորման ընտրանքները, յուրաքանչյուրը օբյեկտ՝ value (պահվող) և label (ցուցադրվող) դաշտերով։' }
]" />

`api.client`-ի և `api.admin`-ի յուրաքանչյուր գրառում երթուղի է, որը սերվերը մատուցում է `/api/client/plugins/{id}/...` և `/api/admin/plugins/{id}/ext/...` հասցեների տակ։ Սերվերը ստուգում է մուտքը, կանչողի իրավասությունը, CSRF-ը և հարցումների սահմանափակումը՝ նախքան պլագինը կաշխատի։

<SettingTable :settings="[
  { name: 'method', type: 'string', default: '', description: 'Get, Post, Put, Patch կամ Delete։' },
  { name: 'path', type: 'string', default: '', description: 'Ուղին պլագինի նախածանցից ներքև՝ սկզբում շեղ գիծ, ապա փոքրատառ լատինական տառեր, թվեր, գծիկներ և ընդգծման նշաններ կամ {parameter} հատվածներ, օրինակ՝ /invoices/{id}։ Առանց դատարկ հատվածի և առանց .. հատվածի։ Նույն մեթոդն ու ուղին կարելի է հայտարարել մեկ անգամ յուրաքանչյուր տարածքի համար։' },
  { name: 'permission', type: 'string', default: '', description: 'Միայն հաճախորդի երթուղիների համար՝ հաճախորդի իրավասության անունը, կամ Any՝ ցանկացած մուտք գործած կանչողի համար։ Ադմինի երթուղին իրավասություն չի հայտարարում, քանի որ ադմինի տարածքը պաշտպանված է միայն ադմինի քաղաքականությամբ (PLUGIN_ADMIN_PERMISSION_DECLARED)։' },
  { name: 'rateLimit', type: 'string', default: 'Default', description: 'Հարցումների սահմանափակման քաղաքականությունը՝ Default, Strict (թանկ կամ զգայուն երթուղիների համար, օրինակ՝ հաղորդագրություններ ուղարկելը) կամ Heavy (հազվադեպ, ծանր աշխատանքի համար, օրինակ՝ արտահանումը)։' },
  { name: 'streaming', type: 'boolean', default: 'false', description: 'Երբ true է, երթուղին պատասխանում է server-sent events հոսքով՝ մեկ պատասխանի փոխարեն։ Հոսքային երթուղին նաև ենթարկվում է միաժամանակյա կապերի սահմանաչափի։' }
]" />

`ui.client`-ը և `ui.admin`-ը յուրաքանչյուրը պարունակում են `menus` և `pages`։ Յուրաքանչյուր էջ՝

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Էջի նույնականացուցիչը, եզակի յուրաքանչյուր տարածքում՝ 1-ից 64 փոքրատառ լատինական տառ, թիվ, գծիկ և ընդգծման նշան, սկսվում է տառով կամ թվով։' },
  { name: 'path', type: 'string', default: '', description: 'Էջի ուղին վահանակում՝ պլագինի նախածանցից ներքև, նույն կանոններով, ինչ api ուղին։' },
  { name: 'title', type: 'string', default: '', description: 'Էջի վերնագիրը։' },
  { name: 'view', type: 'string', default: '', description: 'Փաթեթի ներսի ուղի դեպի տեսքի փաստաթուղթը, որը նկարագրում է էջը։ Սերվերը ցուցադրում է այն իր սեփական բաղադրիչներով, ուստի բրաուզերում պլագինի ոչ մի կոդ չի աշխատում։' },
  { name: 'permission', type: 'string', default: '', description: 'Միայն հաճախորդի էջերի համար՝ հաճախորդի իրավասության անունը կամ Any։ Ադմինի էջի վրա չի թույլատրվում։' }
]" />

Մենյուի յուրաքանչյուր գրառում՝

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Գրառման նույնականացուցիչը, եզակի պլագինի ներսում։' },
  { name: 'label', type: 'string', default: '', description: 'Մենյուում ցուցադրվող տեքստը։' },
  { name: 'page', type: 'string', default: '', description: 'Նույն տարածքի այն էջի id-ն, որը բացում է գրառումը։' },
  { name: 'icon', type: 'string', default: '', description: 'Պատկերակի անունը՝ 1-ից 64 փոքրատառ լատինական տառ, թիվ և գծիկ։ Բաց թողեք վահանակի լռելյայն պատկերակի համար։' },
  { name: 'order', type: 'number', default: '0', description: 'Դիրքը մենյուում, ամենափոքրը՝ առաջինը։' }
]" />

`ui.slots`-ի յուրաքանչյուր գրառում վիջեթ է դնում սերվերի առաջարկած սլոտում։ Սլոտների ցանկը տարբերակավորված է. սերվերն առաջարկում է `client.dashboard.cards` (առանց կոնտեքստի), `client.service.tabs` (կոնտեքստի բանալի՝ `serviceId`), `admin.client.panels` (`clientId`) և `admin.service.panels` (`serviceId` և `clientId`)։ Ցանկում չեղած սլոտը կամ սլոտի չառաջարկած կոնտեքստի բանալին մերժվում է։

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Վիջեթի նույնականացուցիչը, եզակի սլոտի ներսում՝ փոքրատառ լատինական տառեր, թվեր, գծիկներ և ընդգծման նշաններ։' },
  { name: 'slot', type: 'string', default: '', description: 'Սլոտի id-ն, վերևի չորսից մեկը։' },
  { name: 'view', type: 'string', default: '', description: 'Փաթեթի ներսի ուղի դեպի տեսքի փաստաթուղթը, որը նկարագրում է վիջեթը։' },
  { name: 'title', type: 'string', default: '', description: 'Վիջեթի հետ ցուցադրվող վերնագիրը։' },
  { name: 'order', type: 'number', default: '0', description: 'Դիրքը սլոտի վիջեթների մեջ, ամենափոքրը՝ առաջինը։' },
  { name: 'permission', type: 'string', default: '', description: 'Միայն հաճախորդի սլոտների համար՝ հաճախորդի իրավասության անունը կամ Any։' },
  { name: 'productIds', type: 'number[]', default: '[]', description: 'Ապրանքներ, որոնց կապված է վիջեթը. այն երևում է միայն այնտեղ, որտեղ սլոտի ծառայությունը պատկանում է դրանցից մեկին։ Դատարկ արժեքի դեպքում վիջեթը երևում է բոլոր ապրանքների համար։ Ադմինիստրատորը կարող է փոխել կապը պլագինի սեփական էջի Կարգավորումներ ներդիրում։' },
  { name: 'contextKeys', type: 'string[]', default: '[]', description: 'Կոնտեքստ, որն անհրաժեշտ է վիջեթին սլոտից։ Սերվերը ստուգում է բանալիները կանչողի համար և պլագինին փոխանցում է միայն դրանք։' }
]" />

### Արտաքին հետկանչեր {#callbacks-from-outside}

Վճարային համակարգը դիմում է վահանակի սերվերին սերվերից սերվեր, առանց մուտք գործած օգտատիրոջ՝ քարտի webhook, նախնական ստուգում և հաստատում, բանկի արդյունքի URL։ `IPluginEndpoints`-ն իրականացնող պլագինը կարող է ստանալ դրանք հանրային դռնից՝ առանց վճարային համակարգի կոդը սերվերում պահելու։ Սա բաց է ցանկացած տեսակի պլագինի համար. վճարային պլագինը իր մանիֆեստում նշում է `"capabilities": ["endpoints"]`, և նրա դասը `IPaymentPlugin`-ի կողքին իրականացնում է `IPluginEndpoints`. App պլագինին capability պետք չէ։ Capability-ն բացում է միայն այս դուռը։ App չհանդիսացող պլագինի `api.client` և `api.admin` երթուղիները, էջերը, մենյուներն ու սլոտները չեն մատուցվում՝ անկախ այն բանից, թե ինչ է նա հայտարարել։ Մանիֆեստը, որը նշում է `endpoints`, բայց նրա դասը չի իրականացնում `IPluginEndpoints`, բեռնելիս մերժվում է `PLUGIN_ENDPOINTS_NOT_IMPLEMENTED` սխալով, իսկ այն պլագինը, որը դա չի նշել, իր հետկանչերին պատասխանում է նույն `404 PLUGIN_ROUTE_NOT_FOUND`-ով, ինչ անհայտ պլագինը։

Յուրաքանչյուր հետկանչ հայտարարեք `api.callbacks`-ում՝ երթուղիների ցանկում, որտեղ `method`-ի և `path`-ի կանոնները նույնն են, ինչ `api.client`-ում (`permission` թույլատրված չէ, `streaming`-ը նույնպես. `rateLimit`-ը անտեսվում է, քանի որ դուռն ունի իր սեփական սահմանաչափը)՝

```json
{
  "api": {
    "callbacks": [
      { "method": "Post", "path": "/webhook" },
      { "method": "Post", "path": "/confirm/{step}" }
    ]
  }
}
```

Սերվերը մատուցում է դրանք `/api/plugins/{id}/callback/...` հասցեի տակ, ուստի վերևի երկրորդ երթուղին `POST /api/plugins/{id}/callback/confirm/result` է։ Այդ հասցեն տվեք վճարային համակարգին։

Ինչ է անում սերվերը՝

- Պատասխանում է միայն տեղադրված և միացված պլագինի հայտարարված հետկանչին։ Անհայտ պլագինը, անջատվածը կամ չկարգավորվածը, չհայտարարված ուղին և սխալ մեթոդը բոլորն ստանում են նույն `404 PLUGIN_ROUTE_NOT_FOUND` պատասխանը, ուստի դուռը երբեք չի ցույց տալիս, թե ինչ է տեղադրված։ `api.client` և `api.admin` երթուղիները դրա միջով հասանելի չեն։
- Մուտք չկա և CSRF վերնագիր չկա։ Պլագինը ստանում է `call.Area == PluginArea.Callback`, առանց հաճախորդի հղման, առանց իրավասությունների, կանչողի ֆիքսված հղում `callback` և պլագինի ընդհանուր խանութը։
- Մարմինը փոխանցվում է բայթ առ բայթ, երբեք չի վերլուծվում և նորից չի սերիալիզացվում, ուստի դրա վրայի ստորագրությունը շարունակում է ստուգվել։ `call.Headers`-ը պարունակում է հարցման վերնագրերի թույլատրված ցանկը ճիշտ այնպես, ինչպես ստացվել են (տես ստորև), իսկ `call.Query`-ն՝ հարցման տողը։
- Հետկանչը կարող է պատասխանել `PluginReply.Raw(status, body, contentType)`-ով՝ այն վճարային համակարգերի համար, որոնք սպասում են պարզ պատասխանի, օրինակ՝ `OK` որպես `text/plain`. բայթերը, կարգավիճակը և media type-ը գրվում են այնպես, ինչպես տրվել են, `X-Content-Type-Options: nosniff` վերնագրով։ Raw պատասխանն ընդունվում է միայն հետկանչի վրա (հաճախորդի կամ ադմինի երթուղու վրա դա պլագինի սխալ է՝ `PLUGIN_FAILED`), նրա media type-ը պետք է լինի `text/plain`, `application/json`, `application/xml`, `application/x-www-form-urlencoded` կամ `text/html` (մնացած ամեն ինչ, ներառյալ սկրիպտը, `PLUGIN_FAILED` է), և նրա մարմինը սահմանափակվում է `PluginApi__MaxBodyBytes`-ով։ Յուրաքանչյուր raw պատասխան, որը HTML չէ, նաև կրում է `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` վերնագիրը։
- Հետկանչը կարող է պատասխանել `PluginReply.Redirect(location, status)`-ով (301, 302, 303, 307 կամ 308, լռելյայն՝ 303), օրինակ՝ դարպասի էջից վերադարձող վճարողին արդյունքը ցույց տվող էջ ուղարկելու համար։ Հոսթը գրում է կարգավիճակը և `Location` վերնագիրը՝ առանց մարմնի. պատասխանը չի քեշավորվում և ռեֆերեր չի փոխանցում։ Վերահասցեավորումն ընդունվում է միայն հետկանչի վրա (հաճախորդի կամ ադմինի երթուղու վրա դա պլագինի սխալ է՝ `PLUGIN_FAILED`)։ Հոսթը հասցեն կրկին ստուգում է և ավելի խիստ է, քան SDK-ն. հասցեն կա՛մ վահանակի ճանապարհ է (մեկ սկզբնական թեք գիծ, երբեք `//`, առանց կետային հատվածների, առանց կոդավորված թեք կամ հակադարձ թեք գծի, երբեք `/api`-ի տակ), կա՛մ բացարձակ `https` հասցե՝ առանց օգտատիրոջ տվյալների և առանց պորտի, հաճախորդի պորտալի origin-ի կամ մանիֆեստի `externalOrigins`-ում նշված origin-ի վրա։ Հասցեում չկան տողադարձ և այլ կառավարող նիշեր, բացատներ, ASCII-ից դուրս նիշեր (կոդավորեք տոկոսով) և հատված (`#`), և այն չի անցնում 2048 նիշից։ Մնացած ամեն ինչ `PLUGIN_FAILED` է, և `Location` չի գրվում։ Հասցեն երբեք չկառուցեք հարցումից, օրինակ՝ հարցման պարամետրից. թույլատրվածներից դուրս հասցեն միևնույնն է չի անցնի։
- Հետկանչը կարող է պատասխանել HTML էջով՝ `PluginReply.Raw(200, bytes, "text/html; charset=utf-8")`-ով, որպեսզի վճարային համակարգը կարողանա ցույց տալ իր վճարման էջը (օրինակ՝ քայլ բրաուզերում)։ Էջը տրվում է խիստ քաղաքականությամբ, որը պլագինը չի կարող փոխել․ ոչինչ չի բեռնվում, չի միանում, ձև չի ուղարկում և շրջանակ չի բացում, բացի իր մանիֆեստի `externalOrigins`-ում նշված ճշգրիտ `https` աղբյուրներից (wildcard-ը և `http` աղբյուրը ոչինչ չեն նշում), էջը չի կարելի ներդնել շրջանակում, այն չունի բազային հասցե և աշխատում է sandbox-ում (սկրիպտներն ու ձևերը թույլատրված են, բայց առանց վահանակի origin-ի, ուստի այն չի հասնում վահանակի սեսիային ու պահոցին)։ Այն երբեք չի քեշավորվում և referrer չի ուղարկում, որովհետև նրա հասցեն կարող է կրել վճարման թոքեն։ Ներդրված սկրիպտն ու ոճը կատարվում են․ բեռնվող սկրիպտը պետք է գա թվարկված աղբյուրից։
- `call.Headers`-ին հասնում են հարցման միայն այս վերնագրերը՝ `Content-Type`, `Content-Length`, `User-Agent`, `Signature`, `Digest`, `Content-Digest`, `Date`, `Idempotency-Key`, `Webhook-Id`, `Webhook-Timestamp`, `Webhook-Signature`, և ցանկացած `X-*` վերնագիր, բացի `X-Forwarded-*`-ից, `X-Real-IP`-ից և սերվերի սեփականներից (`X-Language`, `X-Requested-With`, `X-Logout-Key`, `X-Service-Key`, `X-Renewed-Access-Token`)։ `Cookie`, `Authorization`, `Proxy-Authorization` և `Host` երբեք չեն փոխանցվում։ Եթե ձեր վճարային համակարգը ստորագրում է այս ցանկում չեղած վերնագիր, ուղարկեք այն որպես `X-*` վերնագիր կամ դրեք մարմնի մեջ։
- Մարմինը սահմանափակվում է `PluginApi__MaxBodyBytes`-ով (դրանից ավելին՝ 413 `PLUGIN_REQUEST_TOO_LARGE`), և դռան ամեն հարցում հաշվվում է ըստ կանչողի հասցեի `RateLimit__PluginCallback`-ի դեմ (դրանից ավելին՝ 429)։
- Սխալը գրանցվում է միայն պլագինի id-ով, երբեք վերնագրով, հարցման տողով կամ մարմնով։

Ինչ պետք է անի պլագինը՝ ինքը ստուգի կանչը (վճարային համակարգի ստորագրությունը, վերահսկիչ գումարը կամ ընդհանուր գաղտնիքը), նախքան դրա մեջ որևէ բանի վստահելը, օգտագործելով սեփական կարգավորումների գաղտնիքը։ Չստուգվող կանչին պատասխանեք `PluginReply.Problem(400, ...)`-ով կամ `403`-ով, իսկ ստուգվողին՝ հաջողության պատասխանով. գործը պահեք իդեմպոտենտ, քանի որ վճարային համակարգերը նույն իրադարձությունը առաքում են մեկից ավելի անգամ։ Սերվերում ոչինչ չի ասում, որ կանչը իսկական է։

Այս կանոններից որևէ մեկը խախտող մանիֆեստը մերժվում է տեղադրման և գործարկման ժամանակ `PLUGIN_*` մանիֆեստի սխալի կոդով, որը նշում է խախտող անդամը (`PLUGIN_CALLBACK_INVALID`՝ իրավասություն հայտարարող կամ հոսքային հետկանչի համար, `PLUGIN_ROUTE_PATH_INVALID` և `PLUGIN_ROUTE_DUPLICATE`՝ ուղու և կրկնությունների համար)։ Ճշգրիտ տեսակների համար կարդացեք `backend/src/Hostpanel.Sdk/Plugins/Manifest`-ը։

### Հոսթին պատվեր կարդալու խնդրանք {#order-read}

Վճարային պլագինը, որի հետկանչը իմացել է, որ պատվերը հավանաբար փոխվել է (վեբհուկ կամ վճարողի վերադարձ), կարող է խնդրել հոսթին կարդալ այն հիմա՝ չսպասելով հոսթի սեփական ժամանակացույցին։ Դրա համար պետք է SDK 3.11.0 կամ ավելի նոր տարբերակ, և այն պարտադիր չէ. ստուգեք տիպի ստուգմամբ և աշխատեք առանց դրա, եթե հոսթը չի աջակցում.

```csharp
if (call.Host is IPluginHostPaymentApi payment)
{
    await payment.RequestOrderReadAsync(gatewayOrderId, ct);
}
```

Խնդրանքը ակնարկ է, ոչ թե ապացույց. պլագինը ոչինչ վճարված չի նշում։ Հոսթը պատվերը գտնում է կանչող պլագինի սեփական id-ով, կանչում է `GetStatusAsync` և վճարումը գրանցում է միայն այդ պատասխանով՝ նույն ճանապարհով, ինչ վճարողի վերադարձը և վճարումների համադրման աշխատանքը, ուստի կրկնությունը անվտանգ է, իսկ սխալ գումարը մերժվում է ինչպես նախկինում։ Հոսթը կարող է անտեսել խնդրանքը և երբեք չի ասում պլագինին՝ կարդացե՞լ է ինչ-որ բան։ Նա անտեսում է անհայտ պատվերը, այլ պլագինի պատվերը, նոր փորձի կողմից փոխարինված սեսիան, այն id-ն, որը դատարկ է, 255 նիշից երկար է կամ ունի կառավարող նիշ, ինչպես նաև մեկ պատվերի համար `RateLimit__PluginOrderRead__PermitLimit` (6) խնդրանքից ավելին `RateLimit__PluginOrderRead__WindowSeconds` (60) վայրկյանում։ Պլագինը պետք է աշխատի նաև առանց դրա։

Կարգավիճակի ընթերցումը երբեք գումար չի շարժում։ Եթե հոսթը կարդում է պլագինի միջոցով արդեն փակված հաշիվ-ապրանքագրի պատվերը, և դարպասն այժմ պատասխանում է `Declined` (պայմանագիրը այն օգտագործում է նաև վերադարձի, չեղարկման և վիճարկված վճարման համար), նա հաշիվ-ապրանքագրում և վճարումների հաշվառման մեջ ոչինչ չի փոխում և վճարման սեսիայի համար մեկ անգամ էլ. փոստով տեղեկացնում է անձնակազմին, եթե հաշիվ-ապրանքագիրն ինքը չի ցույց տալիս այդ դարպասով վերադարձ։

`Reversed` պատասխանը միակ բացառությունն է։ Հոսթը երբեք չի գործում միայն հետկանչի կամ վեբհուքի հիման վրա․ նա ինքն է կանչում `GetStatusAsync` և չեղարկում է միայն այն դեպքում, երբ պատասխանը `Reversed` է, իսկ հաշիվ-ապրանքագիրը պարզապես վճարված է (չկա վերադարձ, կրեդիտ նոտա կամ ընթացքի մեջ գտնվող վերադարձ, և դա հաշվեկշռի համալրում չէ)։ Այդ դեպքում նա գրանցում է այն գումարի չեղարկումը, որը դարպասը դեռ պահում է որպես վճարված, ավելացնում է համապատասխան գրառումը հաշվառման մեջ, հաշիվ-ապրանքագիրը վերաբացում է որպես չվճարված, նամակ է ուղարկում անձնակազմին և հաճախորդին և փակում է վճարման սեսիան, այնպես որ կրկնվող հետկանչը, երկրորդ ընթերցումը կամ համադրման առաջադրանքը չեն կարող նույն վճարումը երկու անգամ չեղարկել։ Երբ հաշիվ-ապրանքագիրը միանշանակ չէ, `Reversed`-ը մշակվում է ինչպես `Declined`-ը վերևում․ ոչինչ չի փոխվում, և անձնակազմը տեղեկացվում է մեկ անգամ։

Հոսթի պահանջած վերադարձը կրում է `RefundInstruction.TransactionId` (SDK 3.11.0 կամ ավելի նոր). այն գործարքի id-ն, որը պլագինն ինքն է հայտնել, երբ վճարումը դարձել է վճարված, կամ `null`, եթե հոսթը ունի միայն պատվերի id-ն։

### Capabilities {#capabilities}

2-րդ տարբերակի մանիֆեստը կարող է թվարկել `capabilities`, յուրաքանչյուրը SDK-ի `PluginCapabilities`-ից մի անուն՝

| Capability | Թույլատրվում է | Պահանջում է | Պլագինի դասը նաև պետք է իրականացնի |
|------------|------------|-------|--------------------------------------|
| `storedCredentials` | միայն `Payment` |  | `IStoredCredentialPlugin` |
| `paymentReturn` | միայն `Payment` |  | `IPaymentReturnPlugin` |
| `endpoints` | ցանկացած տեսակ |  | `IPluginEndpoints` |
| `tax` | ցանկացած տեսակ |  | `ITaxPlugin` |
| `fulfilment` | ցանկացած տեսակ | | `IFulfilmentPlugin`; սերվերը նրան հայտնում է վճարված, վերադարձված և ժամկետանց թվային հաշիվների մասին (SDK 3.24.0, հոսթ 0.23.0)։ `Fulfilment` տեսակի պլագինին հնարավորություն պետք չէ |
| `provisioningPanel` | միայն `Provisioning` |  | `IProvisioningPanelPlugin` |
| `provisioningPanelLogin` | միայն `Provisioning` | `provisioningPanel` | `IProvisioningPanelLoginPlugin` |
| `provisioningPanelPackages` | միայն `Provisioning` | `provisioningPanel` | `IProvisioningPanelPackagesPlugin` |
| `provisioningPanelAccount` | միայն `Provisioning` | `provisioningPanel` | `IProvisioningPanelAccountPlugin` |
| `virtualServer` | միայն `Provisioning` |  | `IVirtualServerPlugin` |
| `virtualServerList` | միայն `Provisioning` |  | `IVirtualServerListPlugin` |
| `virtualServerSnapshots` | միայն `Provisioning` | `virtualServer` | `IVirtualServerSnapshotPlugin` |
| `virtualServerBackups` | միայն `Provisioning` | `virtualServer` | `IVirtualServerBackupPlugin` |
| `virtualServerFirewall` | միայն `Provisioning` | `virtualServer` | `IVirtualServerFirewallPlugin` |
| `virtualServerConsole` | միայն `Provisioning` | `virtualServer` | `IVirtualServerPlugin`՝ `CreateConsoleSessionAsync`-ի աջակցությամբ |
| `virtualServerSshKeyRequired` | միայն `Provisioning` | `virtualServer` | `IVirtualServerPlugin`. հոսթը պատվերի ժամանակ պահանջում է SSH հանրային բանալի և միշտ փոխանցում է այն `CreateServerAsync`-ին։ Առանց root գաղտնաբառի սերվերը պատասխանում է `SshKeyOnly` |
| `virtualServerPowerOff` | միայն `Provisioning` | `virtualServer` | `IVirtualServerPowerOffPlugin`. `StopServerAsync`-ը դառնում է մեղմ անջատում, իսկ `PowerOffServerAsync`-ը՝ սնուցման կոշտ անջատում |
| `virtualServerScheduledTerminate` | միայն `Provisioning` | `virtualServer` | `IVirtualServerScheduledTerminatePlugin`. հոսթը կանչում է `TerminateOrScheduleServerAsync`՝ `TerminateServerAsync`-ի փոխարեն |
| `registrarOperations` | միայն `Registrar` |  | `IRegistrarOperationsPlugin` |
| `registrarEmailForwarding`, `registrarDnsManagement`, `registrarWhois`, `registrarChildNameservers`, `registrarDnssec`, `registrarRestore`, `registrarDomainList`, `registrarSuggestions`, `registrarBalance` | միայն `Registrar` |  | համապատասխան ինտերֆեյսը, օրինակ՝ `IRegistrarWhoisPlugin` `registrarWhois`-ի համար |

Հոսթինգ-վահանակի, վիրտուալ սերվերի, registrar-ի կամ `tax` capability հայտարարելը պլագինին թույլ է տալիս բեռնվել և capability-ն ցույց է տալիս
պլագինների էջում։ Սերվերը կանչում է հոսթինգ-վահանակի պայմանագրերը (տես [Հոսթինգ-վահանակի պլագիններ](#hosting-panel-plugins)) և registrar-ի (տես «Գրանցողի պլագիններ» ստորև). վիրտուալ սերվերի և `tax` պայմանագրերը դեռ չի կանչում. գործառույթը սկսում է օգտագործել մեկը, երբ թողարկվում է, իսկ
պլագինը, որը այն հայտարարում է ավելի շուտ, բեռնվում է, բայց նրան երբեք չեն դիմում։

Գրանցողի պլագինը, որի գրանցամատյանին ստանդարտ կոնտակտից ավելին է պետք, դա հայտարարում է մանիֆեստի `domainFields` բլոկում (մանիֆեստի տարբերակ 2). յուրաքանչյուր հավաքածու նշում է `zones`-ը, որին վերաբերում է, սեփականատիրոջ տեսակը `holder` (`any`, `individual` կամ `organization`), `operations` (`register`, `transfer`, `contactChange`) և հարցվող `fields`-ը, յուրաքանչյուրը՝ բանալիով, պիտակով, տեսակով (`text`, `textarea`, `select`, `date`, `number`, `url`), պարտադիր լինելու նշանով և ըստ ցանկության երկարությամբ, կաղապարով ու տարբերակներով։ Հոսթը դաշտերը ցուցադրում է պատվերի ձևակերպման ժամանակ, փոխանցման պատվերում և կոնտակտի ձևերում, արժեքները ստուգում է SDK-ի `PluginDomainFieldRules`-ով մինչև պատվերի ձևակերպումը և մինչև գրանցողին դիմելը, պահում է գաղտնագրված և պլագինին փոխանցում առանց փոփոխության՝ որպես գրանցման, փոխանցման և կոնտակտի փոփոխման համատեքստերի `ExtendedAttributes`։ Հոսթը ոչ մի գոտու մասին ոչինչ չգիտի. ինչ է հարցվում և որ գոտիների համար, վերցվում է միայն ձեր մանիֆեստից։

`App` պլագինը պատասխանում է երթուղիներին և ցուցադրում է էջեր, մենյուներ ու սլոտներ՝ առանց ինչ-որ բան հայտարարելու։ Ցանկացած այլ տեսակ, որը հայտարարում է
`api` երթուղիներ կամ `ui` մենյուներ, էջեր կամ սլոտներ, պետք է հայտարարի `endpoints`, այլապես փաթեթը մերժվում է տեղադրման ժամանակ և բաց է թողնվում
գործարկման ժամանակ (`PLUGIN_ENDPOINTS_NOT_DECLARED`)։ Այսպես է մեկ պլագինը, օրինակ՝ կրեդիտներ վաճառող `Fulfilment` պլագինը,
նաև հաճախորդին տալիս էկրան։ Անհայտ անունը, երկու անգամ հայտարարված անունը, capability-ն այն տեսակի վրա, որը չի կարող այն կրել
(`storedCredentials`՝ `Payment`-ից տարբեր տեսակի վրա, `virtualServer`՝ `Registrar`-ի վրա) կամ capability-ն առանց այն capability-ի, որ նա
պահանջում է (`virtualServerSnapshots` առանց `virtualServer`-ի), մերժվում է նույն կերպ (`PLUGIN_CAPABILITY_NOT_ALLOWED`)։

`serverSettings` հայտարարող մանիֆեստը առանց `provisioningPanel`-ի կամ `virtualServer`-ի մերժվում է `PLUGIN_MANIFEST_SERVER_SETTINGS_NOT_ALLOWED`-ով, իսկ սերվերի կարգավորման սխալ կամ կրկնվող բանալին կամ `connectionRole` նշող կարգավորումը՝ `PLUGIN_MANIFEST_SERVER_SETTING_KEY_INVALID`-ով։

Հայտարարված capability-ն ստուգվում է դասի դեմ պլագինը ակտիվացնելիս։ Եթե դասը չի իրականացնում
capability-ի խոստացած ինտերֆեյսը, պլագինը ոչ մի բանի համար չի ակտիվանում, ներառյալ իր սեփական տեսակի կանչերը. վճարային
պլագինը, որը հայտարարում է `storedCredentials`՝ առանց `IStoredCredentialPlugin`-ը իրականացնելու, վճարումներ չի ընդունում, իսկ
fulfilment պլագինը, որը հայտարարում է `endpoints`՝ առանց `IPluginEndpoints`-ը իրականացնելու, fulfilment կանչեր չի ստանում։
Ադմինի մատյանը նշում է պլագինը և capability-ն։

### Գրանցողի պլագիններ {#registrar-plugins}

Գրանցողը այն պլագինն է, որի id-ն նշում է TLD-ն կամ դոմենը. ադմինիստրատորը այն ընտրում է տեղադրված գրանցող պլագինների ցանկից, իսկ
հոսթը պահում է id-ն։ Պահված արժեքը համեմատվում է պլագինի id-ի հետ՝ առանց տառատեսակի (մեծ ու փոքր տառերի) հաշվի առնելու։ Հոսթը
կանչում է գրանցող պլագինը միայն այն դեպքում, երբ այն հայտարարում է `registrarOperations`, և փոխանցվող կապը կազմում է պլագինի
պահված կարգավորումներից՝ ըստ նրանց `connectionRole`-ի (տես ստորև), այնպես որ հոսթը չգիտի ձեր կարգավորումների ոչ մի բանալի։ Պլագինը,
որը միացված չէ, չունի պարտադիր կարգավորում կամ գտնվում է տվյալների միգրացիայի մեջ, համարվում է չկարգավորված, և նրա դոմենները
պատասխանում են `REGISTRAR_NOT_CONFIGURED`։

Ինչ է միացնում յուրաքանչյուր capability-ն էկրաններում.

| Capability | Ինչ է անում հոսթը |
|---|---|
| `registrarOperations` | հասանելիության ստուգում, գրանցում, տրանսֆեր, երկարացում, ակտիվության ստուգում, անվանային սերվերներ, կոնտակտ, արգելափակում, գաղտնիություն, ինքնաերկարացում, EPP կոդ, ելքային տրանսֆեր, DNS գրառումներ, TLD գներ և Test Connection |
| `registrarDnsManagement` | DNS կառավարման անջատիչը և դոմենի DNS գրառումների բաժինը |
| `registrarEmailForwarding` | փոստի վերահասցեավորման անջատիչը և նրա կանոնները |
| `registrarWhois` | WHOIS հարցումը |

Գրանցողի մյուս capability-ները (մնացորդ, երեխա անվանային սերվերներ, DNSSEC, վերականգնում, դոմենների ցանկ, առաջարկներ) ընդունվում են և
ցուցադրվում, բայց հոսթը դրանք դեռ չի կանչում։ Գործողությունը, որի capability-ն պլագինը չի հայտարարել, թաքցվում է ադմինիստրատորի վահանակում
և պորտալում, իսկ եթե այն այնուամենայնիվ պահանջվի, պատասխանում է `REGISTRAR_OPERATION_UNSUPPORTED`։

Մերժման պատճառը դառնում է մեկ կոդ և մեկ նախադասություն օգտատիրոջ լեզվով, իսկ ձեր սեփական տեքստը երբեք չի ցուցադրվում.

| Պատճառ | Կոդ |
|---|---|
| `DomainUnavailable` | `REGISTRAR_DOMAIN_UNAVAILABLE` |
| `TldNotSupported` | `REGISTRAR_TLD_NOT_SUPPORTED` |
| `EppCodeInvalid` | `REGISTRAR_EPP_CODE_INVALID` |
| `TransferNotAllowed` | `REGISTRAR_TRANSFER_NOT_ALLOWED` |
| `ContactInvalid` | `REGISTRAR_CONTACT_VALIDATION_FAILED` |
| `NameserverInvalid` | `REGISTRAR_NAMESERVER_INVALID` |
| `DnsRecordInvalid` | `REGISTRAR_DNS_RECORD_INVALID` |
| `InsufficientFunds` | `REGISTRAR_INSUFFICIENT_FUNDS` |
| `AccessDenied` | `REGISTRAR_ACCESS_DENIED` |
| `Other` | `REGISTRAR_ORDER_UPSTREAM_FAILED` |

Պատվերը, որը պլագինը ընդունել է, բայց չի ավարտել, վերադարձվում է `Pending` կամ `RequiresPolling`-ով, և հոսթը նորից հարցնում է
`CheckDomainActiveAsync`-ի միջոցով։ Երկարացումը կրում է `CurrentExpiresAt`-ը՝ հոսթի պահած ժամկետը, այնպես որ արդեն կատարված երկարացումը
ստանում է `AlreadyApplied` պատասխան, այլ ոչ թե գումարը երկրորդ անգամ գանձում։ Բացառությունը նշանակում է, որ արդյունքն անհայտ է, և երբեք
չի ընթերցվում որպես մերժում։ Պրեմիում գնով անունը համարվում է անհասանելի, քանի որ հոսթը վաճառում է TLD-ի գնով։

### Սերվերային մոդուլներ {#server-modules}

`Provisioning` պլագինը, որը հայտարարում է `provisioningPanel`, `virtualServer` կամ `virtualServerList`, իր սպասարկած սերվերային
մոդուլները թվարկում է `serverModules`-ում, օրինակ՝ `"serverModules": ["example-panel"]`. դրանք կարճ անուններ են, որոնցից ադմինը ընտրում է
սերվերի կառավարման վահանակի տեսակը, և սերվերը այդ մոդուլների սերվերները ուղարկում է պլագինին։ Յուրաքանչյուր id 1-ից 50 ASCII տառ է,
թվանշան, գծիկ, կետ կամ ընդգծում, id-ները չեն կրկնվում (մեծատառը հաշվի չի առնվում), իսկ ցանկում կա առնվազն մեկը։
Պլագինը, որը այդ capability-ներից ոչ մեկը չի հայտարարում, մոդուլներ չի թվարկում։ Այս կանոնը խախտող ցանկը մերժվում է տեղադրման և
գործարկման ժամանակ `PLUGIN_MANIFEST_SERVER_MODULES_INVALID`-ով։

### Հոսթինգ-վահանակի պլագիններ {#hosting-panel-plugins}

`Provisioning` պլագինը, որը հայտարարում է `provisioningPanel` և իրականացնում է `IProvisioningPanelPlugin`-ը, կանչվում է յուրաքանչյուր
սերվերի համար, որի մոդուլը սպասարկում է։ Սերվերը դրան դիմում է նույն կոդով, որով կառավարում է սեփական վահանակները, ուստի պատվերը,
ծառայությունը և սերվերների էկրանները նույնը են աշխատում՝ ով էլ կառավարի վահանակը։

| Գործողություն | Երբ է սերվերը այն կանչում |
| --- | --- |
| `CreateAccountAsync` | պատվերը կամ ծառայության կարգավորումն անցնում է պրովիժնինգ |
| `SuspendAccountAsync`, `UnsuspendAccountAsync` | ծառայությունը կասեցվում է և նորից ակտիվանում |
| `TerminateAccountAsync` | ծառայությունը դադարեցվում է |
| `ChangePackageAsync`, `ChangePasswordAsync` | հաճախորդը կամ աշխատակիցը փոխում է փաթեթը կամ գաղտնաբառը |
| `CreateSsoLinkAsync` | կառավարման վահանակ մուտքի հղումը **Բացել վահանակը** կոճակի հետևում։ Հղումը սերվերն ինքն է ստուգում, ուստի պլագինը ստուգումը կրկնելու կարիք չունի. այն բացվում է միայն որպես `https` հասցե՝ առանց օգտանվան, սերվերի սեփական հոսթի անունով կամ այն հոսթով, որով կանչվում է նրա API-ն, հակառակ դեպքում՝ `SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED`։ Այդպիսի հղում չունեցող վահանակը պատասխանում է `NotSupported`. այդ դեպքում կոճակը անցնում է `GetLoginDetailsAsync`-ին, եթե հայտարարված է `provisioningPanelLogin` |
| `ListAccountsAsync`, `GetUsageAsync` | սկավառակի օգտագործման հաշվետվությունը. հաշիվները էջ առ էջ, ապա յուրաքանչյուրի օգտագործումը |
| `TestConnectionAsync` | «Ստուգել կապը» սերվերի վրա և հաշիվների քանակի պարբերական համաժամեցումը |
| `GetLoginDetailsAsync` | հաշվի մուտքի տվյալները, միայն երբ հայտարարված է `provisioningPanelLogin`. առանց դրա սերվերը պատասխանում է, որ գործողությունը չի աջակցվում։ **Բացել վահանակը** դրանք ցույց է տալիս (մուտքի էջ, օգտանուն, դոմեն, սերվերի հասցե, երբեք գաղտնաբառ), երբ `CreateSsoLinkAsync`-ը պատասխանում է `NotSupported`։ Մուտքի էջը պետք է լինի բացարձակ `http` կամ `https` հասցե՝ առանց օգտանվան, հակառակ դեպքում սերվերը պատասխանում է `SERVICE_CREDENTIALS_UPSTREAM_FAILED` |
| `GetAccountAsync` | ծառայության համաժամեցումը վահանակի հետ և ընթերցումը հաշիվ ստեղծելուց հետո. մեկ հաշիվ իր հղումով, միայն երբ հայտարարված է `provisioningPanelAccount`. առանց դրա սերվերը պատասխանում է, որ գործողությունը չի աջակցվում |
| `ListPackagesAsync` | ծառայության **Փոխել փաթեթը** երկխոսությունը, միայն երբ հայտարարված է `provisioningPanelPackages`. վահանակի առաջարկած փաթեթների անունները ցուցադրվում են ընտրելու ցանկով։ Առանց այդ հնարավորության պլագինի դեպքում սերվերը պատասխանում է `PANEL_OPERATION_NOT_SUPPORTED`, և երկխոսության մեջ մնում է դաշտը, որտեղ անունը մուտքագրվում է ձեռքով |

**Մեկ հաշվի ընթերցում։** Plugin-ը, որը նաև իրականացնում է `IProvisioningPanelAccountPlugin`-ը և հայտարարում է `provisioningPanelAccount`-ը, թույլ է տալիս սերվերին կարդալ մեկ հաշիվ իր `ProvisioningRef`-ով. կարգավիճակը, դոմենը, փաթեթը և, եթե վահանակը հայտնում է, `IpAddress`-ը (IPv4 կամ IPv6 հասցե տեքստային տեսքով, մնացածը անտեսվում է)։ Դաշտը, որը վահանակը թողել է `null`, ցուցադրվում է որպես չհայտնված։ Սերվերը կարդում է հաշիվը ստեղծելուց անմիջապես հետո՝ IP հասցեն ծառայությանը գրանցելու համար, և երբ աշխատակիցը ծառայության վրա սեղմում է **Համաժամեցնել վահանակի հետ**։ Ընթերցումը վահանակում ոչինչ չի փոխում։ Համաժամեցումը աղբյուր է համարում հարթակը. վերը նշված գործողություններով այն խնդրում է վահանակին կասեցնել կամ վերսկսել հաշիվը ծառայությանը համապատասխան և փաթեթը փոխել ապրանքի փաթեթով, պահված գաղտնաբառը սահմանում է միայն եթե աշխատակիցը նշել է վանդակը, և գրանցում է վահանակի հայտնած IP հասցեն։ Դոմենը միայն ցուցադրվում է և երբեք չի փոխվում։ Առանց այս հնարավորության համաժամեցումը պատասխանում է `PANEL_OPERATION_NOT_SUPPORTED`, իսկ հաշիվ ստեղծելուց հետո անհաջող ընթերցումը միայն գրանցվում է մատյանում, և ծառայությունը տրամադրվում է։

**Ինչ պլագին է սպասարկում սերվերը.** Սերվերի մոդուլի նույնացուցիչը համեմատվում է յուրաքանչյուր պլագինի `serverModules`-ի հետ՝ առանց
մեծատառի ու փոքրատառի տարբերության, ուստի `DirectAdmin` պահված սերվերը սպասարկում է `directadmin` հայտարարած պլագինը։ Պահվածից ոչինչ չի
վերագրվում. ծառայությունը պահում է իր սերվերը և `ProvisioningRef`-ը, իսկ սերվերի արդեն պահած մուտքի տվյալները պլագինին հասնում են
`PanelServerConnection`-ով։ Մեկ մոդուլը սպասարկում է մեկ պլագին. եթե այն հայտարարել են երկու տեղադրված պլագին, յուրաքանչյուր կանչ
մերժվում է `PANEL_PLUGIN_CONFLICT`-ով։ Պլագինը, որը տեղադրված է, բայց անջատված է, կարգավորված չէ, սպասում է տվյալների միգրացիայի կամ
չի իրականացնում հայտարարած capability-ն, պատասխանում է `PANEL_PLUGIN_UNAVAILABLE`, և սերվերը երբեք չի անցնում մեկ այլ պրովայդերի։
Թարմացնելուց առաջ տեղադրեք և միացրեք պլագինը, եթե տեղակայման սերվերները կառավարվել են վահանակով, որը դարձել է պլագին։

**Ինչ է անում պատասխանը.** Յուրաքանչյուր գործողություն պատասխանում է `PanelOperationOutcome`-ով.

| Արդյունք | Սերվերում |
| --- | --- |
| `Succeeded`, `AlreadyApplied` | Գործողությունը կատարված է։ Կատարվածի կրկնությունը հաջողություն է, ուստի կրկնելը անվտանգ է։ |
| `Pending` | Վահանակը ընդունեց աշխատանքը և ինքն է ավարտում այն։ Ստեղծումից բացի բոլոր գործողությունների համար սերվերը այն համարում է կատարված և գրանցում է մատյանում։ Ստեղծման դեպքում ծառայությունը մնում է սպասման մեջ, իսկ կանչողին ասվում է `PROVISIONING_PENDING`՝ կրկին փորձելու համար. երբ հաշիվը պատրաստ լինի, այդ օգտանվան համար պատասխանեք `AlreadyApplied`, և հաջորդ փորձը այն կընդունի։ |
| `NotFound` | Վահանակում այդպիսի հաշիվ չկա՝ `PANEL_ACCOUNT_NOT_FOUND`։ Արդեն բացակայող հաշվի դադարեցումը համարվում է կատարված։ |
| `NotSupported` | `PANEL_OPERATION_NOT_SUPPORTED`։ |
| `Refused` | `PanelRefusalReason`-ի կոդը. `PackageUnknown`-ը՝ `PANEL_PACKAGE_UNKNOWN`, `UsernameInvalid`-ը՝ `PANEL_USERNAME_INVALID`, `DomainInvalid`-ը՝ `PANEL_DOMAIN_INVALID`, `PasswordRejected`-ը՝ `PANEL_PASSWORD_REJECTED`, `LimitReached`-ը՝ `PANEL_LIMIT_REACHED`, `AccessDenied`-ը՝ `PANEL_ACCESS_DENIED`, մյուս բոլոր պատճառները՝ `PANEL_REFUSED`։ Ընթերցողը տեսնում է այդ կոդի նախադասությունը իր լեզվով, ոչ թե պլագինի տեքստը։ |

Պլագինի բացառությունը գրանցվում է միայն պլագինի նույնացուցիչով, գործողությամբ և բացառության տիպով, առանց հաղորդագրության, իսկ
պատասխանը ընդհանուր արտաքին համակարգի սխալն է։ Բացառությամբ ավարտված ստեղծումը արդյունքը թողնում է անհայտ
(`PROVISIONING_OUTCOME_UNKNOWN`), և կրկնությունը հաշիվը կընդունի, եթե այն կա, ուստի ստեղծումը պետք է լինի իդեմպոտենտ ըստ օգտանվան և
արդեն գոյություն ունեցող հաշվի համար պատասխանի `AlreadyApplied`. դա ստուգում է `ProvisioningContract.AssertCreateIsIdempotentAsync`-ը։

**Կապը.** Պլագինը սերվերը ստանում է այնպես, ինչպես պահում է սերվերը. հոսթի անուն, հասցե, `UseSsl`, օգտանուն, մուտքի հեշ, API թոքեն և
`Password`, իսկ `Port`-ը null է, քանի որ սերվերը վահանակի պորտ չի պահում։ Գաղտնիքները մատյանի տողում և բացառության մեջ տպվում են `***`
տեսքով, և պլագինը դրանցից ոչ մեկը չի գրանցում։ Պահված գաղտնաբառը կարդացվում է միայն պլագինի կանչի համար. սերվերում ներկառուցված
ոչ մի պրովայդեր այն չի ստանում։

### Վիրտուալ սերվերների պլագիններ {#virtual-server-plugins}

`Provisioning` պլագինը, որը հայտարարում է `virtualServer` և իրականացնում է `IVirtualServerPlugin`, կանչվում է իր մոդուլի յուրաքանչյուր
սերվերի համար՝ նույն պրովիժինինգի կոդի միջոցով, ինչ հոսթինգի վահանակը. վիրտուալ սերվերը հոսթին հայտնի սերվերի վրա ծառայություն է։
Ծառայությունը որ տեսակի պլագինով է սպասարկվում, որոշվում է մեկ տեղում՝ սերվերի մոդուլը սպասարկող պլագինի հնարավորությամբ,
երբեք՝ մոդուլի անունով։ Մոդուլը, որը սպասարկում է նաև հոսթինգի վահանակի պլագինը, մնում է վահանակի պլագինին։

| Գործողություն | Երբ է հոսթը կանչում այն |
| --- | --- |
| `CreateServerAsync` | պատվերի պրովիժինինգը։ Ծառայության դոմենը սերվերի անունն ու հոսթի անունն է (պահվում է առաջին կանչից առաջ, ուստի կրկնությունը նույն անունն է ուղարկում, իսկ պլագինը պատասխանում է `AlreadyApplied` նույն հղումով), ապրանքի փաթեթի անունը պլանն է, ծառայության գաղտնաբառը՝ root-ի գաղտնաբառը։ Ապրանքը դեռ պատկեր չի նշում, ուստի պատկերի ID-ն դատարկ է։ |
| `SuspendServerAsync`, `UnsuspendServerAsync` | աշխատակիցը կամ բիլինգի ցիկլը կասեցնում կամ վերսկսում է ծառայությունը։ |
| `TerminateServerAsync` | ծառայությունը դադարեցվում է։ Սերվերը, որ հարթակում այլևս չկա, համարվում է ջնջված։ |
| `TerminateOrScheduleServerAsync` (`IVirtualServerScheduledTerminatePlugin`, հայտարարվում է որպես `virtualServerScheduledTerminate`) | ծառայությունը դադարեցվում է՝ `TerminateServerAsync`-ի փոխարեն այն հարթակի համար, որը սերվերը ջնջում է միայն ավելի ուշ (օրինակ՝ վճարված ժամկետի վերջում)։ Պլագինը պատասխանում է `VirtualServerTermination.RemovalScheduledAt`, հոսթը դադարեցնում է ծառայությունը, պահում է ամսաթիվը և այլևս չի ուղարկում դադարեցումը. կրկնությունը պատասխանում է `AlreadyApplied` նույն ամսաթվով։ |
| `ChangePlanAsync` | ծառայության **Change package**։ |
| `TestServerConnectionAsync` | սերվերի **Test connection**՝ ադմինի վահանակում։ |
| `StartServerAsync`, `StopServerAsync`, `RebootServerAsync` | հաճախորդը սեղմում է **Միացնել**, **Անջատել** կամ **Վերագործարկել** ակտիվ ծառայության **Սերվերի կառավարում** քարտում։ |
| `PowerOffServerAsync` (`IVirtualServerPowerOffPlugin`, հայտարարվում է որպես `virtualServerPowerOff`) | աշխատակիցը սեղմում է **Ստիպողաբար անջատել**, կամ հաճախորդը, եթե ապրանքը թույլ է տալիս (`allowClientForcePowerOff`)։ Կոճակը ցուցադրվում է միայն եթե պլագինը հայտարարում է այդ հնարավորությունը։ Իդեմպոտենտ է, ինչպես կանգնեցումը։ |
| `RebuildServerAsync` | հաճախորդը վերակառուցում է սերվերը։ Հոսթը նախ կարդում է `ListImagesAsync`-ը և մերժում է պատկերի ID, որը ցանկում չկա (`PANEL_IMAGE_UNKNOWN`), նախքան պլագինին կանչելը։ Այն ուղարկում է հոսթի ստեղծած root գաղտնաբառը։ Այն նաև ուղարկում է ծառայության SSH հանրային բանալին `SshPublicKey`-ում, քանի որ վերակառուցումը ջնջում է նախորդ տեղադրման բանալիները. `virtualServerSshKeyRequired` հայտարարող պլագինի համար այն երբեք `null` չէ, իսկ առանց բանալու ծառայությունը մերժվում է `PRODUCT_SSH_KEY_REQUIRED`-ով՝ նախքան պլագինին կանչելը։ |
| `ResetRootPasswordAsync` | հաճախորդը խնդրում է root-ի նոր գաղտնաբառ. հոսթն ուղարկում է իր ստեղծածը։ |
| `CreateConsoleSessionAsync` | հաճախորդը բացում է կոնսոլը։ Կանչվում է միայն եթե պլագինը հայտարարում է `virtualServerConsole`։ Կոնսոլը հասցե է (`Url`) կամ, կառուցվածքային ձևով, վերջնակետ (`VirtualServerConsole.FromEndpoint`. `Protocol` `Vnc`, `Serial` կամ `Web`, `Host`, `Port` և գաղտնի `Password`), որը հաճախորդը բացում է իր սեփական կլիենտով. հոսթը ստուգում է այն, տալիս է մեկ անգամ և երբեք չի գրանցում գաղտնաբառը։ Այդ ձևով պատասխանող պլագինը `minHostVersion`-ը դնում է հոսթի առաջին թողարկմանը, որը այն ցուցադրում է։ |
| `GetServerUsageAsync` | քարտը կարդում է սերվերի վիճակը և օգտագործումը։ |
| `ListImagesAsync` | քարտը թվարկում է վերակառուցման համար հասանելի պատկերները, իսկ ապրանքի ձևը թվարկում է պատկերները, որոնցից սերվերը կարելի է ստեղծել և վերակառուցել։ |
| `ListPlansAsync` | ապրանքի ձևը թվարկում է պլանները, որոնցով կարելի է որոշել ապրանքի չափը. ընտրված պլանը պահվում է որպես ապրանքի փաթեթ և ստեղծման ժամանակ ուղարկվում է որպես պլան։ Պլանը կարող է ունենալ `DisplayName`, երբ հարթակի պլանների անունները եզակի չեն և `Name`-ը պարունակում է պլանի ID-ն. ձևը ցուցադրում է `DisplayName ?? Name`, իսկ հոսթը շարունակում է պահել և ուղարկել `Name`-ը։ |
| `ListServersAsync` (`IVirtualServerListPlugin`, հայտարարվում է որպես `virtualServerList`) | Սերվերների ցանկի **Հարթակի սերվերները** էջ առ էջ կարդում է հարթակի սերվերները կուրսորով՝ դրանք հոսթի ծառայությունների հետ համեմատելու համար։ Պլագինը, որը չի հայտարարել այն, պատասխանում է `PANEL_OPERATION_NOT_SUPPORTED`։ |

Պատասխանները նույնն են, ինչ հոսթինգի վահանակինը. `Succeeded`, `AlreadyApplied` և `Pending` նշանակում են կատարված, `NotFound`՝
`PANEL_ACCOUNT_NOT_FOUND`, `NotSupported`՝ `PANEL_OPERATION_NOT_SUPPORTED`, իսկ մերժումը պատասխանում է իր `PanelRefusalReason`-ի կոդով։
Պլագինը, որ չի կարող դնել իրեն ուղարկված root գաղտնաբառը և ստեղծում է իրենը, վերադարձնում է այն `VirtualServerInstance.GeneratedPassword`-ում,
և հոսթը պահում է այն ծառայության մեջ։ Բացառություն նետող պլագինը գրանցվում է միայն պլագինի ID-ով, գործողությամբ և բացառության տեսակով,
իսկ բացառություն նետած ստեղծումը ծառայությունը թողնում է սպասման մեջ `PROVISIONING_OUTCOME_UNKNOWN`-ով, և կրկնությունը սերվերը գտնում է անունով։
Հարթակի ստեղծած root գաղտնաբառը (`VirtualServerRootPassword.GeneratedPassword`) այն է, որ ցուցադրվում է հաճախորդին, իսկ եթե այն չկա՝
հոսթի ուղարկածը։ Հոսթը պատասխանում է այն մեկ անգամ՝ `Cache-Control: no-store`-ով, և երբեք չի պահում, չի գրանցում լոգում և աուդիտում։
Կոնսոլի հասցեն նույնպես հավատարմագիր է. հոսթը այն փոխանցում է միայն եթե դա բացարձակ `https` հասցե է առանց user info-ի, իսկ `ExpiresAt`-ը
նշված է, ապագայում է և ոչ ավելի քան մեկ ժամ հեռավորության վրա (հարթակը, որը չի հայտնում հասցեի ժամկետը, մերժվում է
`SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED`-ով), և այն երբեք չի գրանցվում լոգում։ Հասցեն կարող է լինել ցանկացած հոսթում, քանի որ հարթակները կոնսոլները
մատուցում են իրենց հոսթերից, ուստի ժամկետը կարճ պահեք։ Բացասական կամ թիվ չհանդիսացող օգտագործման թվանշանը դեն է նետվում, իսկ 100-ից բարձր
պրոցեսորի օգտագործումը ցուցադրվում է որպես 100։ Պլանների ցանկը և սերվերների ցուցակը կարդում է ադմինիստրատորը. ցուցակը հետևվում է մինչև վերջին էջը (առավելագույնը 1000 էջ), և դրանից ոչինչ չի փոխվում։

**Միայն SSH բանալի։** Հարթակը, որը root-ին գաղտնաբառ չի տալիս, ստեղծման ժամանակ պատասխանում է `VirtualServerInstance.SshKeyOnly`՝ առանց `GeneratedPassword`-ի և `PasswordUnknown`-ի։ Հոսթը ծառայությունը նշում է որպես միայն SSH բանալիով հասանելի, գաղտնաբառ չի պահում, ցուցադրում է «Մուտք միայն SSH բանալիով» և root գաղտնաբառի վերակայում չի առաջարկում (`SERVICE_SSH_KEY_ONLY`)։ Պլագինը, որի հարթակը չի կարող սերվեր ստեղծել առանց բանալու, հայտարարում է `virtualServerSshKeyRequired`. պատվերը, փորձաշրջանը և աշխատակցի ստեղծումը պահանջում են ED25519 հանրային բանալի, մերժում են բացակայող կամ սխալ բանալին (`PRODUCT_SSH_KEY_REQUIRED`, `PRODUCT_SSH_KEY_INVALID`) և միշտ այն ուղարկում են `VirtualServerCreateContext.SshPublicKey`-ում. պլագինը առանց բանալու ստեղծումը մերժում է `PanelRefusalReason.Other`-ով։ Պատասխանը ստուգում է `VirtualServerContract.AssertSshKeyOnlyIsReportedAsync`-ը։

### Հոսթինգի վահանակի պլագինի SSH-գործակալի պրոֆիլը {#ssh-agent-profile}

Վահանակի պլագինի սերվերի SSH բանալիները կարելի է կառավարել այն SSH-գործակալի միջոցով, որը պահում է սերվերը (տես [SSH բանալիների գործակալ](../servers/ssh-key-agent.md))։ Գործակալին պրոֆիլ է պետք, որն ասում է, թե ինչպես ճանաչել վահանակի հաշիվները. պլագինը բերում է իրենը, ուստի սերվերը ոչ մի վահանակ չի անվանում։ `provisioningPanel` հայտարարող պլագինը մանիֆեստում նշում է `sshAgentProfile` և ֆայլերը դնում է իր փաթեթում.

| Ուղին փաթեթում | Ինչ է պարունակում |
| --- | --- |
| `agent/profile.conf` | Պրոֆիլը՝ մեկ ֆայլ գործակալի սեփական կարգավորման ձևաչափով (մեկ `[agent]` բաժին)։ Առավելագույնը 8 ԿիԲ։ `provider`-ը պետք է հավասար լինի `sshAgentProfile`-ին, իսկ `binding`-ը պետք է դատարկ լինի, որովհետև սերվերը այն սահմանում է յուրաքանչյուր սերվերի համար։ Թույլատրվում է սահմանել միայն գործակալի ճանաչած բանալիները, իսկ `helper_dir`-ը և `account_check_command`-ը պետք է մնան `/usr/local/libexec/hostpanel-ssh-key-agent`-ի ներսում։ |
| `agent/helpers/<name>` | Փոքր ծրագրեր, որոնք գործակալը գործարկում է պրոֆիլի համար, մեկական ֆայլ ուղղակի թղթապանակում, տեղադրվում են պրոֆիլի օգնականների թղթապանակում։ Առավելագույնը 32 ֆայլ՝ յուրաքանչյուրը մինչև 64 ԿիԲ։ Անունը՝ տառ կամ թիվ, ապա տառեր, թվեր, կետեր, ընդգծումներ կամ գծիկներ։ |

Ֆայլերը ներառված են փաթեթի ստորագրության մեջ, ինչպես մնացածը, իսկ սերվերը դրանք ստուգում է `Hostpanel.Sdk.Packaging` փաթեթով՝ նույն կոդով, որը դուք գործարկում եք հրապարակելուց առաջ (`PluginAgentPackageChecker`)։ Կանոնը խախտող պրոֆիլը մերժվում է տեղադրման ժամանակ (`PLUGIN_MANIFEST_SSH_AGENT_PROFILE_INVALID`, `PLUGIN_MANIFEST_SSH_AGENT_PROFILE_NOT_ALLOWED`, `PLUGIN_SSH_AGENT_PROFILE_MISSING`, `PLUGIN_SSH_AGENT_PROFILE_FILE_INVALID` և `PLUGIN_SSH_AGENT_HELPER_INVALID`)։ Կանոնից առաջ տեղադրված պլագինը մնում է բեռնված, իսկ նրա սերվերները պարզապես չունեն տեղադրելու պրոֆիլ՝ մատյանում մեկ նախազգուշացմամբ։

Այն սերվերի համար, որի մոդուլը սպասարկում է պլագինը, սերվերը պրոֆիլը առաջարկում է սերվերի SSH երկխոսության մեջ և նրա համար հավաքում է տեղադրման փաթեթ՝ գործակալը և նրա ֆայլերը, գումարած պլագինի պրոֆիլը և օգնականները, ամեն անգամ նույն կերպ փաթեթավորված, ուստի ադմինիստրատորի տեսած SHA256-ը համընկնում է ներբեռնվածի հետ (`GET /api/public/ssh-agent/bundle.tar.gz?profile=<id>`. այն նույնականացուցիչի համար, որը ոչ մի բեռնված պլագին չի բերում, պատասխանը 404 `SSH_AGENT_PROFILE_NOT_FOUND` է)։ Պլագինի ֆայլը փոխարինում է սերվերի ներկառուցված ֆայլին նույն ուղով։ Պրոֆիլի նույն նույնականացուցիչով երկու պլագին չեն թույլատրվում. երկրորդը բեռնվում է առանց իր պրոֆիլի։

### Registrar-ի կապի դերեր {#registrar-connection-roles}

`Registrar` պլագինը կարող է նշել, registrar-ի կապի որ անդամն է լրացնում կարգավորումը, այդ կարգավորման `connectionRole`-ով՝
`accountName`, `apiKey` (`secret` կարգավորում), `apiUrl` (`url` կարգավորում), `clientIp` կամ `testMode` (`boolean` կարգավորում)։ Դերը
տրվում է միայն մեկ կարգավորման, իսկ պլագինը, որը որևէ դեր է տալիս, տալիս է և՛ `accountName`, և՛ `apiKey`։ Այս կանոնը խախտող մանիֆեստը
մերժվում է `PLUGIN_MANIFEST_CONNECTION_ROLE_NOT_REGISTRAR`, `PLUGIN_MANIFEST_CONNECTION_ROLE_DUPLICATE`,
`PLUGIN_MANIFEST_CONNECTION_ROLE_TYPE_MISMATCH` կամ `PLUGIN_MANIFEST_CONNECTION_ROLES_INCOMPLETE`-ով։ Սրանք փաթեթավորման
փաթեթի ստուգումներն են, ուստի հրապարակելուց առաջ փաթեթը ձեր պլագինի վրա գործարկելը դրանք գտնում է առաջինը։

### Վահանակի տրանսպորտը {#the-panel-transport}

Հոսթինգ-վահանակի, վիրտուալ սերվերի կամ registrar-ի պլագինը կոնստրուկտորում ընդունում է `IPanelTransport` և յուրաքանչյուր հարցում կառուցում է
նրա տված կլիենտով, իսկ սեփական `HttpClient` չի ստեղծում։ Սերվերի կլիենտը մերժում է loopback, link-local և ամպային մետատվյալների
հասցեները, վերահասցեավորում չի հետևում (3xx պատասխանը պլագինին հասնում է առանց փոփոխության), հարցումը երբեք չի կրկնում և հրաժարվում է 120
վայրկյանից։ `CreateClient(server)`-ը պետք է խնդրել, երբ պլագինը խոսում է սերվերի հետ, որի համար ունի `PanelServerConnection`. եթե
օպերատորը սերվերի ձևում նշել է «Վստահել այս սերվերի ինքնաստորագրված վկայականին», այդ կլիենտը ընդունում է այդ սերվերի հոսթի անվան
վկայականը և ուրիշ ոչ մեկինը։ Կարգավորումը միայն օպերատորինն է և լռելյայն անջատված է. պլագինը սեփական
անջատիչ չունի։ Սերվերը վահանակի պորտ չի պահում, ուստի `PanelServerConnection.Port`-ը `null` է, և պլագինը օգտագործում է իր լռելյայն պորտը։
`PanelServerConnection`-ը նաև կրում է `UseSsl` և `Password`՝ այնպես, ինչպես սերվերը դրանք պահում է։ Պլագինը տիրապետում է իրեն տրված `HttpClient`-ին և աշխատանքն ավարտելիս ազատում է այն (`using var http = transport.CreateClient(server);`)։

`fields`-ի յուրաքանչյուր գրառում՝

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Կարգավորման բանալին, որը կարդացվում է GetConfig(key)-ով։' },
  { name: 'label', type: 'string', default: '', description: 'Ինտեգրացիայի էջում դաշտի կողքին ցուցադրվող պիտակը։' },
  { name: 'type', type: 'string', default: 'text', description: 'Դաշտի տեսակը՝ text, secret, select կամ textarea։' },
  { name: 'required', type: 'boolean', default: 'false', description: 'Երբ true է, ինտեգրացիայի էջը ցույց է տալիս Կարգավորված չէ, քանի դեռ այս դաշտը չի լրացվել։' }
]" />

## Կայքեր և տվյալների բազաներ հաճախորդի հոսթինգում {#hosting-access}

Պլագինը, որը ինչ-որ բան տեղադրում է հաճախորդի հոսթինգում (կայքերի կառուցիչ, խանութ, տեղակայման գործիք), կարող է խնդրել
հոսթից ստեղծել իրեն անհրաժեշտ կայքը և տվյալների բազան, այլ ոչ թե հաճախորդից խնդրել դա անել ձեռքով։ Պահանջվում է SDK 3.9.0
կամ ավելի նոր։ Անհրաժեշտը հայտարարեք մանիֆեստում և աշխատանքի ժամանակ կարդացեք `IPluginHostHostingApi`-ով, որը ընդլայնում է
`IPluginHostApi`-ը՝ առանց այն փոխելու։

```json
"hostAccess": ["websites", "databases"]
```

```csharp
if (host is IPluginHostHostingApi hosting)
{
    var capabilities = await hosting.GetHostingCapabilitiesAsync(serviceId, ct);
    if (capabilities.Websites && capabilities.PhpVersions.Contains("8.3"))
    {
        var site = await hosting.EnsureWebsiteAsync(
            serviceId, new PluginWebsiteSpec("app.example.com", "sites/app", "8.3", DocumentRootMayBeLink: true), ct);
        var database = await hosting.EnsureDatabaseAsync(serviceId, "shop", ct);
    }
}
```

| Մեթոդ | Պահանջում է | Ինչ է անում |
|-------|-------------|-------------|
| `GetHostingCapabilitiesAsync` | `ssh`, `websites`, `databases`-ից որևէ մեկը | Ասում է, թե երեքից որն է սպասարկվում ծառայության համար, և նրա սերվերի PHP տարբերակները։ Մանիֆեստում չհայտարարված տեսակը կարդացվում է որպես false։ |
| `EnsureWebsiteAsync` | `websites` | Ապահովում է, որ կայքը գոյություն ունի նկարագրածի պես։ Նույն նկարագրով կրկնությունը պատասխանում է պահված կայքով՝ առանց սերվերին դիմելու, մեկ այլ նկարագրով թարմացվում են և՛ սերվերը, և՛ գրառումը։ Պատասխանի `PhpCliPath`-ը (SDK 3.16.0) կայքի PHP տարբերակի հրամանային տողի ֆայլի բացարձակ ճանապարհն է, որպեսզի deploy-ը գործարկի նույն PHP-ն, ինչ կայքը. այն null է, երբ կայքը PHP չունի կամ սերվերը ճանապարհը չի հաղորդել։ Կայքը, որը պահվել է մինչ հոսթը ճանապարհը պահելը, հաջորդ կանչի ժամանակ նորից է ստեղծվում՝ այն իմանալու համար։ |
| `RemoveWebsiteAsync` | `websites` | Հեռացնում է այս պլագինի ստեղծած կայքը։ Կրկնակի հեռացումը թույլատրելի է։ |
| `EnsureDatabaseAsync` | `databases` | Ապահովում է, որ պիտակի համար տվյալների բազա գոյություն ունի։ Գաղտնաբառը գտնվում է բազան ստեղծած կանչի պատասխանում և ոչ մի այլ տեղ. կրկնությունը պատասխանում է նույն բազայով՝ դատարկ գաղտնաբառով։ |
| `RemoveDatabaseAsync` | `databases` | Հեռացնում է այս պլագինի ստեղծած բազան։ Կրկնակի հեռացումը թույլատրելի է։ |

Հոսթի կանոնները՝ այս հերթականությամբ. ցանկացած քայլում մերժումը `PluginHostAccessException` է, որի `Failure`-ը նշում է պատճառը։

1. Կանչը հաճախորդի մասից է, կանչողը ունի հաշվի հասանելիությունը կառավարելու իրավունք (նույնը, ինչ հաճախորդի պորտալը պահանջում է SSH բանալիների համար), և մանիֆեստը հայտարարում է այդ տեսակը։ Հակառակ դեպքում `NotAllowed`։
2. Ծառայությունը կանչի հաճախորդինն է։ Գոյություն չունեցող ծառայությունը և օտարինը տալիս են նույն `NotFound`-ը։
3. Ադմինիստրատորը կապել է ծառայության ապրանքը ձեր վիջեթներից մեկին։ Հակառակ դեպքում `NotAllowed`։ Հեռացման համար կապը պետք չէ։
4. Հարցումը վավեր է. հոսթի անունը ծառայության սեփական դոմենն է կամ նրա ենթադոմենը՝ փոքրատառերով. փաստաթղթերի արմատը հաշվի տնային պանակի ներսում մեկից վեց պարզ հատվածից բաղկացած հարաբերական ճանապարհ է (առանց սկզբի կետի, ոչ ավելի քան 200 նիշ). PHP տարբերակը գրված է `8.3`-ի պես. `DocumentRootMayBeLink`-ը պահանջում է PHP տարբերակ. բազայի պիտակը փոքրատառ տառ է և մինչև տասնչորս փոքրատառ տառ կամ թվանշան։ Հակառակ դեպքում `InvalidRequest`։
5. Ծառայությունն ունի հոսթինգի հաշիվ այն սերվերում, որը կարող է կայքեր ստեղծել։ Հակառակ դեպքում `Unavailable`։
6. Հոսթի անունը կամ պիտակը մեկ այլ պլագինինը չէ (`Conflict`), և ծառայությունն ունի 25-ից քիչ կայք և 25-ից քիչ բազա (`LimitReached`)։
7. Պլագինի բյուջեն հաճախորդի հոսթինգի փոփոխությունների համար սպառված չէ (`RateLimit:HostingResources`, լռելյայն րոպեում 10)։ Սպառված բյուջեն տալիս է `ServerUnavailable`. հոսթը չի շարունակում, եթե չի կարողանում հաշվել։
8. Պլագինը դեռ միացված է։ Եթե պլագինը անջատվել է կանչի ընթացքում, այն ստանում է `NotAllowed`, իսկ նոր ստեղծվածը հետ է վերցվում։

Կայքը կամ բազան միշտ ստեղծվում են ծառայության սեփական սերվերում և հաշվում. պլագինի ուղարկածից ոչինչ չի կարող անվանել մեկ
այլը։ Պլագինի ստեղծածը պատկանում է այդ պլագինին. մեկ այլ պլագին չի կարող այն հեռացնել այս API-ով։ Երբ ծառայությունը
դադարեցվում է, հոսթը նրա կայքերն ու բազաները նշում է որպես հեռացված՝ առանց սերվերին դիմելու, քանի որ հոսթինգի հաշիվն այլևս
չկա։ Բազայի օգտատերը կարող է միանալ միայն հենց սերվերից (`127.0.0.1`, պորտ `3306`), ուստի SSH-ով տեղակայող պլագինը օգտագործում
է այն տեղակայումից։ Գաղտնաբառը պահեք այնտեղ, որտեղ պահում եք ձեր սեփական գաղտնիքները, և մի գրեք այն մատյանում. հոսթը տպում է
այն որպես `***`, պատճենը չի պահում, իսկ կորած գաղտնաբառը նշանակում է հեռացնել բազան և ստեղծել նորից։

## Հաճախորդի ծառայության սերվերի կապը {#service-connection}

Պլագինը, որը աշխատում է հաճախորդի ծառայության հետևում գտնվող վահանակի հետ (պահուստային պատճենների ներդիր, օգտագործման էջ, արագ գործողություն ծառայության էջում),
պետք է իմանա, թե որ սերվերում է աշխատում ծառայությունը և ինչ հաշիվ է վահանակը պահում դրա համար։ Սա պահանջում է SDK 3.11.0 կամ ավելի նոր։
Հայտարարեք հասանելիությունը մանիֆեստում և կարդացեք այն աշխատանքի ընթացքում `IPluginHostServiceConnectionApi`-ի միջոցով, որը ընդլայնում է
`IPluginHostApi`-ն՝ առանց այն փոխելու.

```json
"hostAccess": ["serviceConnection"]
```

```csharp
if (host is IPluginHostServiceConnectionApi connections)
{
    PanelAccountContext account = await connections.ResolveServiceConnectionAsync(serviceId, ct);
    // account.Server՝ սերվերը և նրա պահված տվյալները, account.Service.ProvisioningRef՝ հաշվի անունը։
}
```

Հոսթի կանոնները՝ այս հերթականությամբ. ցանկացած քայլում մերժումը `PluginHostAccessException` է, որի `Failure`-ը նշում է պատճառը.

1. Կանչը հաճախորդի մասից է, կանչողը ունի հաշվի գաղտնաբառերը տեսնելու իրավունք (նույնը, ինչ պահանջում է հաճախորդի պորտալը), և մանիֆեստը հայտարարում է `serviceConnection`։ Հակառակ դեպքում `NotAllowed`։ Ադմինիստրատորի կանչը հաճախորդ չունի և ոչինչ չի ստանում։
2. Ծառայությունը կանչի հաճախորդինն է։ Գոյություն չունեցող ծառայությունը և օտարինը տալիս են նույն `NotFound`-ը։
3. Ադմինիստրատորը կապել է ծառայության ապրանքը ձեր վիջեթներից մեկին։ Հակառակ դեպքում `NotAllowed`։ Ձեր մանիֆեստի `productIds`-ը երբեք չի հաշվվում։
4. Ծառայությունը ակտիվ է, ունի պրովիզիոնինգի հղում և նշանակված է սերվերի, որը դեռ գոյություն ունի։ Հակառակ դեպքում `Unavailable`։
5. Պլագինը դեռ միացված է։ Հակառակ դեպքում `NotAllowed`։

Յուրաքանչյուր թույլտվություն գրվում է հաճախորդի գործողությունների մատյանում որպես «Plugin {id} read the server connection of service #{n}», միայն պլագինով և ծառայությամբ,
և տողը պահպանվում է մինչև պատասխանը փոխանցելը։ Մերժումը տող չի գրում։

Պատասխանը պարունակում է այն տվյալները, որոնք հոսթը պահում է սերվերի համար (գաղտնաբառ, API թոքեն և հասանելիության հաշ, յուրաքանչյուրը միայն եթե պահված է)։
Դրանք միայն ձեր վահանակի համար են. ուղարկեք դրանք միայն այնտեղ, մի գրեք մատյանում, մի վերադարձրեք երթուղու պատասխանում և մի պահեք կանչից հետո։
Հոսթի գրած բոլոր հաղորդագրություններում դրանք տպվում են որպես `***`։ Քանի որ հոսթը վահանակի պորտ չի պահում, `Port`-ը `null` է, և պլագինը օգտագործում է իր լռելյայն պորտը, իսկ `AccountId`-ը `null` է,
քանի դեռ սերվերի ձևը այն չի պահում։

Ծառայության ներդիրը հայտարարվում է ինչպես ցանկացած այլ սլոթի վիջեթ։ Ներդիրը դիմում է երթուղուն, իսկ երթուղին ստանում է կապը իր ուղու ծառայության ինդեքսով.

```json
"ui": { "slots": [ { "slot": "client.service.tabs", "id": "backups", "title": "Backups", "contextKeys": ["serviceId"], "view": "views/backups.json" } ] },
"api": { "client": [ { "method": "get", "path": "/backups/{serviceId}", "permission": "ViewProductsServices" } ] }
```

## Սեփական ապրանքների վաճառք {#sales}

Պլագինը կարող է հոսթի պատվերի ձևակերպման և հաշիվ-ապրանքագրերի միջոցով վաճառել միանվագ ապրանքներ, օրինակ՝ կրեդիտների փաթեթներ։ Պետք են SDK 3.24.0 կամ ավելի նոր, հոսթ 0.23.0 կամ ավելի նոր, `hostAccess`-ում `sales` տեսակը, իսկ առաջարկի վճարման մասին իմանալու համար՝ `fulfilment` հնարավորությունը (կամ `Fulfilment` տեսակը) և `IFulfilmentPlugin`-ը։

```json
"manifestVersion": 2,
"capabilities": ["endpoints", "fulfilment"],
"hostAccess": ["sales"],
"minHostVersion": "0.23.0"
```

```csharp
if (call.Host is not IPluginHostSalesApi sales)
{
    return; // հոսթը ավելի հին է
}

// Ադմինի վահանակի կանչ՝ ստեղծել կամ թարմացնել առաջարկը։
var offer = await sales.SaveOfferAsync(
    new PluginOfferSpec("pack-500", "500 credits", null, 9.99m, Metadata: """{"credits":500}"""), ct);

// Հաճախորդի վահանակի կանչ՝ ինչ կարող է գնել այս հաճախորդը, յուրաքանչյուրն իր CheckoutPath-ով։
var offers = await sales.ListOffersAsync(ct);
```

- Պահված առաջարկը կատալոգի սովորական թվային ապրանք է `{pluginId}:{key}` SKU-ով, պլագինի անունը կրող խմբում։ Այն գնվում է մեկ անգամ․ ծառայությունը երկարաձգման ամսաթիվ և կրկնվող գումար չունի, սերվերում ոչինչ չի ստեղծվում, և վիտրինի ապրանքների ընտանիքների էջերում այն չի երևում։ Հաճախորդին ուղարկեք `CheckoutPath`-ով դեպի սովորական պատվերի ձևակերպում։
- Հոսթը SKU-ն պահում է մեծատառերով։ `FulfilmentLine.Sku`-ն համեմատեք առանց ռեգիստրը հաշվի առնելու կամ համադրեք `ProductId`-ով։ Տողի `BillingCycle`-ը `null` է, իսկ դրա `Metadata`-ն այն է, ինչ պահված էր պատվերը ձևակերպելու պահին․ հետագա պահպանումը այն չի փոխում։
- `PluginOffer.Metadata`-ն վերադարձնում է ձեր պահած տվյալները իրենց ներկա տեսքով՝ երկու վահանակի ցուցակներում, ուստի սեփական պատճեն պահել պետք չէ։ Համեմատեք դրանք որպես JSON, ոչ թե որպես տեքստ։ Գաղտնի ոչինչ մի պահեք դրանցում. հաշվի մասին տեղեկացվող ամեն fulfilment պլագին տեսնում է դրա բոլոր տողերի metadata-ն։
- `Price`-ը տեղադրման բազային արժույթով է, զրոյից մեծ, և տասնորդական նիշերը չեն գերազանցում այդ արժույթինը։ Պահելիս այն փոխարկվում է մյուս միացված արժույթների, ուստի փոխարժեքները փոխվելուց հետո նորից պահեք առաջարկը։ Հաճախորդը գինը տեսնում է իր վճարման արժույթով։
- Գրել կարող են միայն ադմինի վահանակի կանչերը։ Հաճախորդի վահանակի կանչը վերադարձնում է միայն այն, ինչ հաճախորդը կարող է գնել, և միայն պատվեր ձևակերպելու իրավունք ունեցողին։
- Պլագինին հասանելի են միայն իր պահած առաջարկները։ `Key`-ը փոքրատառ տառեր ու թվեր են՝ միացված `-`, `_` կամ `.` նշանով, առավելագույնը 32 նիշ․ բանալին և պլագինի id-ն միասին պետք է տեղավորվեն SKU-ի 64 նիշում։
- `RemoveOfferAsync`-ը հանում է ապրանքը վաճառքից և երբեք չի ջնջում այն, ուստի անցած պատվերներն ու հաշիվները պահպանում են այն։ Նույն բանալիով կրկին պահելը վերադարձնում է առաջարկը։
- Քանի դեռ պլագինին հնարավոր չէ հայտնել վճարման մասին (անջատված է, կարգավորված չէ, սպասում է տվյալների միգրացիայի կամ հեռացված է), նրա առաջարկները կատալոգում չեն երևում և չեն պատվիրվում (`PRODUCT_OFFER_UNAVAILABLE`, 409)։ Դրանից առաջ վճարված առաջարկը մատակարարվում է, երբ պլագինը վերադառնում է։ Առաջարկը գնվում է միայն պատվերի ձևակերպման միջոցով։
- Առաջարկի համար պլագինը պետք է ընդունի կատարման կանչերը. առանց `fulfilment` հնարավորության (կամ `Fulfilment` տեսակի) `SaveOfferAsync`-ը մերժվում է `NotAllowed`-ով, և հաճախորդին ոչ մի առաջարկ չի ցուցադրվում։
- Քանի դեռ պլագինը տեղադրված է, բայց նրան հնարավոր չէ հարցնել, ձեր առաջարկով հաշիվը չի կարելի վերադարձնել (`REFUND_ADVICE_UNAVAILABLE`). հեռացնելուց հետո կարելի է։ Այդպիսի հաշիվը հաշվի կրեդիտի տեսքով կրեդիտ-նոտա չի ընդունում (`CREDIT_NOTE_OFFER_REFUND_ONLY`)։ Եթե ամբողջ հաշիվը վերադարձվի նախքան ձեզ վճարման մասին հայտնելը, ձեզ չի հայտնվի ո՛չ վճարումը, ո՛չ վերադարձը։
- Մեկ հաշվում ձեր առաջարկի կողքին կարող են լինել այլ տողեր, օրինակ՝ նույն զամբյուղի դոմենը կամ հոսթինգը։ `OnInvoiceRefundedAsync`-ը կրկին կանչվում է հաշվի յուրաքանչյուր հաջորդ վերադարձի դեպքում․ `RefundedAmount`-ը մինչ այդ պահը վերադարձված ամբողջ գումարն է, իսկ `InvoiceTotal`-ը (SDK 3.24.0)՝ վերադարձի առավելագույնը, ներառյալ հարկը և մյուս տողերը։ `AccountCredit`-ը հաշվի այն մասն է, որը վճարվել է հաճախորդի հաշվեկշռի կրեդիտով։ `InvoiceTotal`-ը դա չի ներառում, ուստի վերադարձի բաժինը հաշվեք երկուսի գումարից։ `RefundAdviceContext`-ն ունի `InvoiceTotal`, `AccountCredit`, `AmountRefunded` և `TaxRate`։
- Առաջարկի ծառայությունը հոսթինգ չէ։ Նրա էջերում չկան ռեսուրսների օգտագործում, գաղտնաբառ, SSH, սակագնի փոփոխություն և չեղարկում, իսկ `client.service.tabs` կամ `admin.service.panels` սլոտի վիջեթը դրա վրա երևում է միայն այն դեպքում, երբ օպերատորը կամ ձեր մանիֆեստի `productIds`-ը վիջեթը կապել է այդ ապրանքին։
- Մերժումը `PluginHostAccessException` է՝ `NotAllowed`, `InvalidRequest`, `Conflict` (SKU-ն զբաղեցրել է այլ ապրանք), `LimitReached` (100 առաջարկ կամ տեղադրման ապրանքների սահմանը), `NotFound` կամ `Unavailable`։

## Արտադրանքների անունները {#product-names}

Պլագինը, որը ցույց է տալիս արտադրանքներ, օրինակ `ListServicesAsync`-ի վերադարձրած յուրաքանչյուր ծառայության
արտադրանքը կամ այն արտադրանքները, որոնցով կարգավորված է ադմինի էջը, կարդում է դրանց անունները
`IPluginHostCatalogApi`-ի միջոցով։ Այս ինտերֆեյսը ընդլայնում է `IPluginHostApi`-ն՝ առանց այն փոխելու։ Պետք է SDK 3.18.0
կամ ավելի նոր, `hostAccess` տեսակ պետք չէ։ Եթե հոսթը ավելի հին է և ինտերֆեյսը չունի, ցույց տվեք id-ն․

```csharp
if (call.Host is IPluginHostCatalogApi catalog)
{
    IReadOnlyList<PluginProduct> products = await catalog.GetProductsAsync(productIds, ct);
    // products holds an id and a name for each product the caller may see, ordered by id.
}
```

Մեկ կանչը ընդունում է առավելագույնը 50 տարբեր id (`IPluginHostCatalogApi.MaxProductIds`), ավելին տալիս է
`ArgumentException`։ Կրկնվող id-ն հաշվվում է մեկ անգամ, իսկ դրական չլինող, գոյություն չունեցող կամ կանչողին չերևացող
id-ն պատասխանում չի լինում։ Արտադրանքն ունի մեկ անուն, որը վերադարձվում է այնպես, ինչպես պահված է։

Ինչ կարելի է կարդալ, կախված է այն վահանակից, որտեղից եկել է կանչը, և դա որոշում է հոսթը․

- Ադմինի վահանակի կանչը՝ հաճախորդով կամ առանց, կարդում է ցանկացած արտադրանք, ներառյալ թաքցվածը և թաքցված խմբի
  արտադրանքը։
- Հաճախորդի բաժնի կանչը կարդում է միայն այն, ինչ այդ օգտատերը տեսնում է պորտալում․ կատալոգում առաջարկվող արտադրանքը
  (ակտիվ, ակտիվ խմբում) կամ հաճախորդի ծառայություններից մեկի արտադրանքը, եթե օգտատերն ունի View Products & Services
  իրավունքը։ Թաքցված արտադրանքը պատասխանում չի լինում, կարծես այն չկա, ուստի հաճախորդի էջը դրա մասին չի իմանում։

## Բլոկների դասավորությունը {#layout-of-blocks}

Պանելը բլոկները դասավորում է ըստ տեսակի, view-ում ոչինչ սահմանել պետք չէ։ Իրար հաջորդող `stat` բլոկները կազմում են սալիկների մեկ ցանց, իսկ `format: "badge"` ունեցող `stat`-ը արժեքը ցույց է տալիս որպես բեյջ։ Իրար հաջորդող `link` բլոկները կազմում են եզրագծով կոճակների մեկ փաթաթվող շարք, իսկ պանելից դուրս տանող հղումը նշվում է արտաքին հղման պատկերակով։ `header` բլոկը պլագինի էջում էջի վերնագիրն է, իսկ հոսթ էջի վիջեթի ներսում դառնում է բաժնի կոմպակտ վերնագիր։ `tabs` բլոկի ներդիրների շարքը ոլորվում է կողքերով, եթե ներդիրները չեն տեղավորվում։ Հաճախորդի էջում, որն ունի workspace դասավորություն, `compact` վերնագիրը տողում թողնում է հիմնական գործողությունը, իսկ մյուսները, եթե երկուսը կամ ավելի են, դնում է մեկ «...» կոճակի տակ։ `tabs` բլոկի `actions`-ը նույնպես այդպիսի մենյուի մեջ է։ Ամեն գործողության տվեք անվանում, որն ինքնին հասկանալի է։

`source` կարդացող բեյջ `stat`-ը կարող է բեյջը գունավորել ըստ պատասխանի՝ `toneWhen`-ով (SDK 3.20.0, հոսթ 0.12.0)․ 1-ից 20 կանոնների ցուցակ, յուրաքանչյուրը ճիշտ `{ "field", "equals", "tone" }`։ `field`-ը կետերով ուղի է բլոկի սեփական `source` երթուղու պատասխանում (ցուցադրվող դաշտը կամ ցանկացած այլ դաշտ), `equals`-ը մեկ արժեք է կամ արժեքների ցուցակ, որոնք համեմատվում են ճիշտ այնպես, ինչպես `visibleWhen`-ում, իսկ `tone`-ը `neutral`, `info`, `success`, `warning`, `danger` կամ `primary` է։ Տոնը տալիս է առաջին կատարված կանոնը, իսկ եթե ոչ մեկը չի կատարվում, բեյջը մնում է չեզոք։ Կանոնները կարդում են նույն պատասխանը, ինչ արժեքը, ուստի լրացուցիչ հարցում չկա։ `toneWhen`-ը ցանկացած այլ տեղում կամ առանց `source`-ի կամ առանց `badge` ձևաչափի `stat`-ի վրա մերժվում է տեղադրման ժամանակ՝ `PLUGIN_VIEW_CONDITION_INVALID`-ով։

```json
{
  "kind": "stat",
  "label": "admin.status",
  "format": "badge",
  "source": { "route": { "method": "get", "path": "/overview" }, "field": "status" },
  "toneWhen": [
    { "field": "connected", "equals": true, "tone": "success" },
    { "field": "connected", "equals": false, "tone": "danger" }
  ]
}
```

## Տեսքի վիճակ {#view-state}

Էջի կամ սլոտի տեսքը (`{ "schema": 1, "blocks": [...] }`) կարող է արձագանքել իր տվյալներին՝ առանց էջը նորից բեռնելու։
Դա անում են երեք ոչ պարտադիր անդամ. բոլորը պահանջում են SDK 2.2.0 կամ ավելի նոր, և տեսքի սխեման մնում է 1։

**Պայմանը** մեկ ձև է, օգտագործվում է `visibleWhen`-ում և `followUp.until`-ում, ճիշտ այս երեք անդամներով՝

```json
{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "site.status", "equals": ["ready", "live"] }
```

- `route`-ը `GET` երթուղի է, որը ձեր մանիֆեստը հայտարարում է էջի կամ սլոտի նույն տարածքում։
- `field`-ը կետերով ուղի է JSON պատասխանի ներսում (յուրաքանչյուր հատվածում տառեր, թվեր, `_` և `-`, առավելագույնը 200 նիշ)։
- `equals`-ը մեկ JSON արժեք է (տող, թիվ, `true`, `false`, `null`) կամ դրանցից 1-ից 20 արժեքի ցանկ։ Պայմանը կատարվում է,
  երբ դաշտը խիստ հավասար է դրանցից մեկին՝ `"1"`-ը չի համընկնում `1`-ի հետ։

**`visibleWhen`**-ը դրվում է ցանկացած բլոկի վրա, ներառյալ վերնագրի գործողությունները և ներդիրների ներսի բլոկները։ Բլոկը ցուցադրվում է միայն այն դեպքում,
երբ պայմանը կատարվում է. քանի դեռ այն կարդացվում է, երբ ընթերցումը ձախողվում է կամ երբ դաշտը բացակայում է, բլոկը մնում է թաքնված։ Այն նորից կարդացվում է,
երբ թարմացվում է բլոկի սեփական `id`-ն։ Թաքցրեք ստեղծման ձևը, երբ կայքն արդեն կա՝

```json
{
  "kind": "form",
  "id": "create-site",
  "visibleWhen": { "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "exists", "equals": false },
  "fields": [
    { "key": "name", "label": "site.name", "type": "text", "required": true },
    { "key": "description", "label": "site.description", "type": "textarea" }
  ],
  "submit": {
    "route": { "method": "post", "path": "/services/{serviceId}/site" },
    "label": "site.create",
    "refresh": ["create-site", "site"],
    "confirm": "site.create.confirm",
    "resetOnSuccess": true
  }
}
```

**Որքան հաճախ է երթուղին կարդացվում։** Էջը ձեր տվյալների մեկ պատկեր է։ Էջի վրա նույն
`GET` երթուղին նշող յուրաքանչյուր բլոկ, պայման և քարտ սպասարկվում է մեկ հարցումով, և վահանակը նորը ուղարկում է միայն այն դեպքում, երբ էջը թարմացվում է (դա պահանջել է
գործողությունը, ձևը, զրույցի քայլը կամ հետագա ստուգումը) այն բանից հետո, երբ ընթերցում չհանդիսացող ցանկացած կանչ ավարտվել է, կամ երբ
զրույցի քայլը սկսվում կամ ավարտվում է։ Ավելի ուշ հայտնվող բլոկը վերցնում է այն պատասխանը, որը էջն արդեն ունի, ուստի մեկ վիճակի երթուղի տասը տեղում նշող էջը
արժե մեկ հարցում թարմացման համար, ոչ թե տասը։ Վահանակը ընթերցում չի պահում այդ պահից հետո, ոչ տասը վայրկյանից հին և ոչ մեկ այլ էջից։ Մի քանի բլոկի կողմից կարդացվող երթուղին
ամեն թարմացման համար դեռ կարդացվում է մեկ անգամ, ուստի այն պահեք էժան պատասխանելու համար։

**`confirm`**-ը ընտրովի է, տեքստի բանալի է և թույլատրվում է միայն ձևի `submit`-ի ներսում։ Նրա տեքստը այն հարցն է, որը վահանակը
տալիս է ձևն ուղարկելուց առաջ՝ թե հաճախորդի պորտալում, թե ադմինում. առանց ընթերցողի համաձայնության ոչինչ չի ուղարկվում։ Այն աշխատում է ինչպես
գործողության բլոկի `confirm`-ը, իսկ այս անդամից հին սերվերը այն անտեսում է և ձևն ուղարկում է անմիջապես։

**`min`**-ը և **`max`**-ը `number` դաշտի թվեր են, երկուսն էլ ընտրովի։ Քայլի կոճակները միջակայքից դուրս չեն գալիս, իսկ այն դաշտը, որի
`min`-ը բացասական չէ, մինուս նշան չի ընդունում։ Սա օգնություն է ընթերցողին, արժեքը շարունակում է ստուգել ձեր երթուղին։ Առանց
`placeholder`-ի դաշտը հաճախորդի բաժնում ցույց է տալիս իր տիպի հուշումը, իսկ ադմին վահանակում՝ իր անվանումը։ Այս անդամներից հին սերվերը դրանք անտեսում է։

**`resetOnSuccess`**-ը `true` է կամ `false`, միայն ձևի `submit`-ի ներսում։ Հաջող ուղարկումից հետո յուրաքանչյուր դաշտ
դատարկվում է։

**`followUp`**-ը դրվում է գործողության բլոկի վրա կամ ձևի `submit`-ի ներսում, ճիշտ `refresh` և `until` անդամներով։ Հաջող կանչից հետո
(և նրա սովորական `refresh`-ից հետո) վահանակը նորից ու նորից կարդում է `until.route`-ը՝ ամեն անգամ թարմացնելով թվարկված բլոկները,
մինչև պայմանը կատարվի (այդ դեպքում ևս մեկ անգամ), փորձերը սպառվեն կամ ընթերցողը լքի էջը։ Ձախողված
ընթերցումը հաշվվում է որպես փորձ։ Դիտարկումը ավելի երկար է ապրում, քան այն սկսած կոճակը, ուստի այն կոճակը, որը թաքցնում է իրեն, երբ իր աշխատանքը
ավարտվել է (նույն տվյալների վրա `visibleWhen`), դիտարկումը չի կանգնեցնում։ Այն նախադասությունը, որով պատասխանել էր գործողությունը, հանվում է, երբ
պայմանը կատարվում է, ուստի «հրապարակվում է» նման տողը չի մնում հրապարակումից հետո։ Ցուցադրեք հրապարակման արդյունքը առանց
էջը նորից բեռնելու՝

```json
{
  "kind": "action",
  "label": "site.publish",
  "route": { "method": "post", "path": "/services/{serviceId}/site/publish" },
  "followUp": {
    "refresh": ["publish-result"],
    "until": {
      "route": { "method": "get", "path": "/services/{serviceId}/site" },
      "field": "publish.state",
      "equals": ["done", "failed"]
    }
  }
}
```

Երկու օրինակներն էլ ենթադրում են, որ տեսքն ունի նաև `site` և `publish-result` id-ներով բլոկներ, և որ մանիֆեստը հայտարարում է
երեք երթուղիները իր `api` բլոկում և պիտակների բանալիները `locales.en`-ում՝

```json
{
  "locales": {
    "en": {
      "site.name": "Site name",
      "site.description": "Description",
      "site.create": "Create site",
      "site.publish": "Publish"
    }
  }
}
```

`refresh`-ը թվարկում է 1-ից 20 բլոկի `id`՝ յուրաքանչյուրը նույն տեսքում առկա։ Յուրաքանչյուր `id` ունեցող բլոկին տվեք իր սեփականը, ցանկացած
կոնտեյներում (ներդիր, վահանակ, վերնագիր)՝ վահանակը մեկ `id` ունեցող բլոկները դիտարկում է որպես մեկ բլոկ, ուստի թարմացումը կհասնի բոլորին,
իսկ դրանցից մեկի նոր follow-up-ը կդադարեցնի մյուսի ընթացիկ follow-up-ը։ Այն տեսքը, որը մեկ `id` տալիս է երկու բլոկի,
մերժվում է տեղադրման ժամանակ (`PLUGIN_VIEW_BLOCK_ID_REPEATED`). այդպիսի տեսքով արդեն տեղադրված պլագինը շարունակում է բեռնվել,
սերվերը գրում է նախազգուշացում իր մատյանում, և վահանակը նկարում է յուրաքանչյուր բլոկ, բայց մեկ `id` ունեցող բլոկների հետ վարվում է որպես մեկի հետ։ Ներդիրի կամ preview աղբյուրի `id`-ն առանձին անուն է և կարող է համընկնել
բլոկի `id`-ի հետ։ Վահանակը որքան հաճախ և որքան երկար է կատարում ստուգումը, սերվերի ընտրությունն է, ոչ ձերը՝ յուրաքանչյուր 3 վայրկյանը մեկ, առավելագույնը 20 անգամ (մոտ մեկ րոպե)։ Երկար աշխատանքը պետք է հաղորդի իր վիճակը
`until` երթուղիով՝ ավելի շատ ժամանակ սպասելու փոխարեն։

**`repeatUntil`**-ը դրվում է գործողության բլոկի վրա կամ ձևի `submit`-ի ներսում, ճիշտ `field` և `equals` անդամներով (կանոնները նույնն են,
ինչ պայմանում), և նախատեսված է մեկ կանչից երկար տևող աշխատանքի համար։ Սերվերը երթուղու կանչն ընդհատում է սահմանաչափից հետո (լռելյայն՝ 30 վայրկյան GET-ի և 120՝ փոփոխության համար), ուստի երկար
աշխատանքը մեկ կանչով կատարում է մեկ քայլ և պատասխանում է, թե որտեղ է հասել։ Վահանակը նույն կանչը նույն մարմնով նորից է ուղարկում, մինչև
հենց այդ կանչի պատասխանի `field`-ը հավասար լինի `equals`-ին՝

```json
{
  "kind": "action",
  "id": "finish-setup",
  "label": "site.finish",
  "route": { "method": "post", "path": "/services/{serviceId}/site" },
  "repeatUntil": { "field": "ready", "equals": true },
  "refresh": ["finish-setup", "site"]
}
```

Կոճակն ամբողջ ընթացքում զբաղված է, իսկ յուրաքանչյուր պատասխանի `message`-ը ցուցադրվում է որպես ընթացք («Քայլ 2՝ 4-ից»)։ `refresh`-ը,
`followUp`-ը, `resetOnSuccess`-ը և `navigate`-ը կատարվում են մեկ անգամ՝ վերջում։ Մերժումը կանգնեցնում է կրկնությունը և ցույց է տալիս իր
նախադասությունը, էջից դուրս գալը նույնպես կանգնեցնում է այն. վահանակը կատարում է առավելագույնը 20 կանչ՝ երկուսի միջև մեկ վայրկյան դադարով։
Ուստի ձեր երթուղին պետք է կարողանա շարունակել՝ յուրաքանչյուր կանչ առաջ է գնում նախորդի ավարտած քայլից, ինչպիսին էլ լինի մարմինը, և ևս մեկ սեղմումն
ավարտում է ընդհատված աշխատանքը։ Այս անդամից հին սերվերը (0.16.1-ից առաջ) այն անտեսում է և մեկ սեղմումով մեկ կանչ է անում, ուստի թողեք ձեռքով
շարունակելու ճանապարհ։ `followUp`-ը միայն հետևում է ինքնուրույն ընթացող աշխատանքին, իսկ `repeatUntil`-ը այն առաջ է տանում։

**`bodySource`**-ը դրվում է հաճախորդի տարածքի գործողության բլոկի վրա և կոճակին ստիպում է ուղարկել այն, ինչ տեսել է ընթերցողը։ Այն պարունակում է
ճիշտ `GET` `route` և 1-ից 10 `fields`, յուրաքանչյուրը մարմնի անդամ (camelCase անուն, ոչ թե պիտակի անդամ, ինչպես `title`)
և այն կետերով ուղին, որից այն կարդացվում է։ Առանց դրա գործողությունը ուղարկում է `{}`, ինչպես նախկինում։

```json
{
  "kind": "action",
  "id": "publish",
  "label": "site.publish",
  "route": { "method": "post", "path": "/services/{serviceId}/site/publish" },
  "labelSource": { "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "publishLabel" },
  "bodySource": {
    "route": { "method": "get", "path": "/services/{serviceId}/site" },
    "fields": { "expectedVersion": "publishVersion" }
  }
}
```

Գործողությունը պահանջում է `id` և `POST`, `PUT` կամ `PATCH` երթուղի, իսկ `labelSource`-ը պետք է կարդա նույն երթուղին. վահանակը
կատարում է մեկ ընթերցում երկուսի համար, ուստի կոճակն ուղարկում է իր պիտակի վրայի արժեքը։ Կոճակն անջատված է, քանի դեռ յուրաքանչյուր անդամ չի կարդացվել
որպես տող, թիվ կամ բուլյան արժեք։ Մարմինը ֆիքսվում է սեղմման պահին։ Մերժված կանչը նորից կարդում է տվյալները և գործողության
`refresh` բլոկները, ուստի կոնֆլիկտին պատասխանեք սեփական նախադասությամբ. արժեքը դեռ ընթացիկ է արդյոք, որոշում է ձեր երթուղին, ոչ թե վահանակը։
Զրույցի իրադարձության արդյունքի քարտի գործողությունը կրում է նույն ձևի բառացի `body`. սխալ ձևավորված `body` ունեցող իրադարձությունը կորցնում է այդ գործողությունը։

Գործողությունը կարող է նոր ներդիրում բացել այն հասցեն, որը վերադարձրել է երթուղին. `openUrlFrom`-ը անվանում է JSON պատասխանի այն դաշտը, որը պարունակում է բացարձակ https URL (օրինակ՝ մեկանգամյա մուտքի հղում)։ Վահանակը սեղմման պահին բացում է դատարկ ներդիր, որպեսզի բրաուզերը դա թույլատրի, կանչից հետո կարդում է դաշտը և ներդիրը ուղարկում է այդ հասցեով միայն եթե այն անցնում է հղման բլոկի նույն ստուգումը (էջի `externalOrigins`-ի աղբյուր, `https://*.example.com` կաղապարը թույլատրում է բոլոր ենթադոմենները)։ Ձախողված կանչը կամ մերժված հասցեն փակում է ներդիրը և ցույց է տալիս սովորական սխալը։ `openUrlFrom`-ը 1-ից 64 տառից, թվից կամ ընդգծումից բաղկացած անուն է՝ երթուղի կանչող և `navigate` չունեցող գործողության վրա. ամեն այլ դեպքում՝ `PLUGIN_VIEW_OPEN_URL_INVALID`։

Այս կանոնները խախտող տեսքը մերժվում է տեղադրման ժամանակ և բաց է թողնվում գործարկման ժամանակ՝ `PLUGIN_VIEW_ACTION_BODY_INVALID` (վատ
`bodySource` կամ սխալ տեղում դրված), `PLUGIN_VIEW_CONDITION_INVALID` (վատ
պայման, `GET` չհանդիսացող պայմանի երթուղի, բլոկից դուրս `visibleWhen`), `PLUGIN_VIEW_FOLLOW_UP_INVALID` (վատ
`followUp` կամ `repeatUntil`, կամ սխալ տեղում դրված, `refresh` id, որը ոչ մի բլոկ չի կրում, `resetOnSuccess`, որը բուլյան չէ կամ `submit`-ում չէ),
և `PLUGIN_VIEW_ROUTE_UNDECLARED`՝ պայմանի երթուղու համար, որը մանիֆեստը չի հայտարարել։

Երկու ստուգում ավելացվեցին այն բանից հետո, երբ պլագիններն արդեն տեղադրված էին, ուստի դրանք կիրառվում են միայն **տեղադրման** ժամանակ՝ `PLUGIN_VIEW_BLOCK_ID_REPEATED`
(մեկ `id` մեկից ավելի բլոկի վրա) և `PLUGIN_VIEW_INVALID`՝ ցուցադրման սխալ տիպի անդամի համար (վերնագրի `compact`,
`titleSource` կամ `subtitleSource`, գործողության `labelSource`, preview-ի `note`, աղյուսակի `display`)։ Այդպիսի տեսքով արդեն
տեղադրված պլագինը սերվերի թարմացման ժամանակ չի հեռացվում. այն բեռնվում է, և սերվերը յուրաքանչյուր խախտման համար մեկ նախազգուշացում է գրում
իր մատյանում։ Ուղղեք դրանք ձեր հաջորդ տարբերակում, քանի որ այն վերբեռնելը մերժվելու է, քանի դեռ չեք ուղղել։

## Աշխատանքային էկրաններ՝ layout, split և preview {#working-screens-layout-split-and-preview}

Պահանջում է SDK 3.2.0 կամ ավելի նոր. տեսքի սխեման մնում է 1։

Հաճախորդի էջը կարող է `plugin.json`-ում սահմանել `"layout": "workspace"` (`PluginPageLayouts`)՝ ամբողջ լայնությամբ, առանց ծառայության կողային մենյուի,
բարակ հղումով դեպի ծառայությունը (որ ծառայությունն է, ցույց է տալիս նրա `{serviceId}` ուղու պարամետրը)։ Բացակայությունը նշանակում է `standard`։ Ադմինի էջը
layout չի ընդունում։ Վատ արժեքը `PLUGIN_PAGE_LAYOUT_UNKNOWN` է։

`split`-ը դնում է երկու վահանակ կողք կողքի, հեռախոսի վրա՝ իրար վրա, և երբեք չի ներդրվում split-ի մեջ (`PLUGIN_VIEW_SPLIT_INVALID`)՝

```json
{ "kind": "split", "panes": [ { "blocks": [ { "kind": "chat", "send": { "method": "post", "path": "/chat" } } ] },
                              { "blocks": [ { "kind": "preview", "sources": [ ] } ] } ] }
```

`preview`-ն ցուցադրում է մեկ հասցե մեկուսացված շրջանակում, միայն հաճախորդի էջում՝

```json
{
  "kind": "preview",
  "id": "site-preview",
  "size": "desktop",
  "sources": [
    { "id": "preview", "label": "site.preview", "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "previewUrl" },
    { "id": "live", "label": "site.live", "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "liveUrl" }
  ]
}
```

Մինչև 5 `sources`, յուրաքանչյուրը ճիշտ `id`, `label`, `GET` `route` և կետերով `field`. `size`-ը `desktop` է կամ `phone`, և
ընթերցողը կարող է փոխել երկուսն էլ։ Վատ ձևը, կամ preview սլոտում կամ ադմինի էջում, `PLUGIN_VIEW_PREVIEW_INVALID` է։

`hp-revision` հարցման պարամետրը վերապահված է վահանակի համար. երբ այն նորից է նկարում preview-ն, հասցեին ավելացնում է `hp-revision`, որպեսզի զննարկիչը քեշի էջով չպատասխանի։ Ձեր էջը չպետք է այդ անունը օգտագործի իր կարիքների համար։

**Ընթերցողին տարրեր ընտրելու հնարավորություն տալը։** Preview-ն կարող է հայտարարել `selection`, իսկ նույն փաստաթղթի զրույցը՝ `"selection": true`. բացակայության դեպքում երկուսն էլ անջատված են՝

```json
"selection": {
  "sources": ["preview"],
  "route": { "method": "post", "path": "/services/{serviceId}/site/selection" },
  "release": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "previewRelease" }
}
```

`sources`-ը այն աղբյուրների id-ներն են, որոնք կարող են ընտրել. կենդանի կայքը թողեք դուրս։ Շրջանակավորված էջը աշխատեցնում է ձեր սեփական սկրիպտը և վահանակի հետ խոսում է `postMessage`-ով, `{ "type": "hostpanel.preview.selection", "version": 1, "release": "...", "event": "ready" | "toggle" | "exit", "id": "..." }`, և վահանակից ստանում է `{ type, version, "event": "state", "active": bool, "selected": [ids] }`։ Ընտրելու կոճակը հայտնվում է միայն `ready`-ից հետո։ `id`-ն տառերից և թվերից կազմված կետերով ուղի է, առավելագույնը 128 նիշ և 20 մեկ ընտրության համար։ **Հաղորդագրությունը պնդում է, երբեք վստահելի չէ.** վահանակն այն ընդունում է միայն իր շրջանակի պատուհանից, ճիշտ այս ձևով, ձեր երթուղու հաղորդած release-ը նշելով, թվարկված աղբյուրի վրա, իսկ `toggle`-ը՝ միայն ռեժիմի միացված ժամանակ. շրջանակի ցանկացած սկրիպտ դեռ կարող է ուղարկել այն։ Ուստի ձեր `route`-ը ստանում է `{ "releaseId", "ids" }` և պատասխանում է `{ "items": [{ "id", "label" }] }`՝ այն id-ներով, որոնք իրոք գիտի, և վահանակը նկարում է միայն այդ պիտակները։ Հաջորդ զրույցի հաղորդագրությունը կրում է `"selection": { "releaseId", "ids" }`, որը ձեր սերվերը պետք է կրկին ստուգի. շրջանակից ոչ մի տեքստ մի վերցրեք։ Ընտրություն ընդունող զրույցը կարող է նաև կրել `selectionActions` (`[{ "label", "text"? }]`). կոճակներ, որոնք երևում են, քանի դեռ ինչ-որ բան ընտրված է։ Յուրաքանչյուրը հաղորդագրության սկզբում գրում է իր `text`-ը, իսկ առանց դրա՝ `label`-ը, և ընթերցողն ինքն է այն ավարտում ու ուղարկում։ `ids`-ն ու `releaseId`-ն երկու երթուղիներում էլ համարեք անվստահելի մուտք. դրանք գալիս են էջի սկրիպտից, ինչ էլ առաջինը ստուգած լինի վահանակը, ուստի ստուգեք դրանք ձեր սեփական տվյալների դեմ և առանց այդ ստուգման երբեք մի օգտագործեք որպես ուղի, հարցման հատված կամ մոդելի համար տեքստ։ Ընտրությունը դատարկվում է, երբ release-ը փոխվում է։ Այդ ժամանակ վահանակը անտեսում է շրջանակը, մինչև նա նորից ասի `ready`, ուստի **շրջանակավորված էջը release-ի փոփոխությունից հետո պետք է նորից ուղարկի `ready`** (նոր փաստաթուղթը դա անում է բեռնվելով. էջը, որը թարմացվում է տեղում, պետք է դա ուղարկի ինքը), այլապես ընտրելու կոճակը մնում է թաքնված։ «Կրկին փորձել» (`resend`) գործողությունը ուղարկում է նույն ընտրությունը, քանի դեռ նրա release-ը preview-ում է. երբ release-ը փոխվել է, վահանակը ոչինչ չի ուղարկում, ընթերցողին ասում է, որ էջը փոխվել է և պետք է նորից ընտրել, և տեքստը թողնում է հաղորդագրության դաշտում, քանի որ ընտրությունից զուրկ հաղորդագրությունը ավելի հեռու կհասներ, քան ընթերցողի ընտրածը։ Վահանակը release-ը կարդում է միայն բլոկը կարդալիս, ուստի **ձեր զրույցի երթուղին պետք է մերժի `releaseId`, որն այլևս preview-ում չէ, խնդրի պատասխանով և նախքան որևէ բան փոխելը**. վահանակի ստուգումը քաղաքավարություն է, իսկ ձերն է, որ պահում է։ Մեկ փաստաթղթում միայն մեկ preview կարող է հայտարարել `selection`, քանի որ պնդումը չի ասում, թե որ preview-ն է այն արել։ Վատ ձևը, երկրորդ ընտրող preview-ն կամ preview ընտրություն չունեցող զրույցի ընտրությունը `PLUGIN_VIEW_SELECTION_INVALID` է։

**Հղումներ ընթերցողի սեփական կայքերին։** Պլագինը հրապարակվում է մեկ անգամ և աշխատում է յուրաքանչյուր տեղադրման վրա, ուստի չի կարող թվարկել
յուրաքանչյուրի դոմենները։ Link բլոկը (և զրույցի քարտի հղումը) կարող է նաև ուղղված լինել ընթերցողի սեփական ակտիվ հոսթինգ ծառայությունների դոմենի `https` origin-ին
ստորև նշված preview-ի նույն կանոնով՝ միայն այն ապրանքի վրա, որը օպերատորը կապել է ձեր պլագինի սլոտի վիջեթներին,
ինչպես դոմենը մուտքագրվել է պատվերի ժամանակ (իր `www` անունով), միայն ծառայությունները տեսնելու իրավունք ունեցող ընթերցողի համար, երբեք
վահանակի սեփական origin-ի։ Նույն ցանկը հասնում է սլոտի վիջեթի տեսքին։ Ուստի «բացել կենդանի կայքը» կամ «բացել փորձնական նախադիտումը» հղումը
`externalOrigins` գրառում չի պահանջում տեղադրման վրա տեղակայված կայքերի համար. origin թվարկեք միայն դրանից դուրս հասցեի համար։ Ադմինի
վահանակը ընթերցողի հաշիվ չունի, ուստի այնտեղ գործում են միայն մանիֆեստի origin-ները։ Ձեր պլագինը չի կարող այս ամենից ոչինչ փոխել։

**Ինչ կարող է շրջանակավորվել։** Երթուղու վերադարձրած հասցեն ցուցադրվում է միայն այն դեպքում, երբ նրա origin-ը ձեր մանիֆեստի
`externalOrigins`-ից մեկն է (զուտ `https` origin) կամ ընթերցողի սեփական ակտիվ հոսթինգ ծառայության դոմենն է այն ապրանքի վրա, որը
օպերատորը կապել է ձեր պլագինի սլոտի վիջեթներին, ինչպես ծառայության դոմենը մուտքագրվել է պատվերի ժամանակ (իր `www` անունով, և միայն
ծառայությունները տեսնելու իրավունք ունեցող ընթերցողի համար. ձեր մանիֆեստի `productIds`-ը չի հաշվվում, ոչինչ կապված չլինելը նշանակում է դոմեններ չկան, իսկ վահանակի
սեփական origin-ը երբեք ցանկում չէ)։ Մնացած ամեն ինչ ոչինչ չի ցուցադրում, առանց հաղորդագրության, և ձեր պլագինը չի կարող
դա փոխել. սերվերը ցանկը գրում է յուրաքանչյուր ընթերցողի համար, և նույն ցանկը նեղացնում է էջի `frame-src`-ը, ուստի բրաուզերը մերժում է
ցանկացած այլ շրջանակ նույնպես։

**Փակ նախադիտում սեփական հոսթի անունով։** Պլագինը, որը նախադիտումը մատուցում է կայքի դոմենի տակ ֆիքսված անունով, օրինակ
`preview.example.com`՝ `example.com`-ի կայքի համար, այդ պիտակը հայտարարում է իր մանիֆեստում.
`"frameSubdomains": ["preview"]` (պահանջում է SDK 3.21.0 կամ ավելի նոր և սերվեր 0.13.0 կամ ավելի նոր)։ Այդ դեպքում սերվերը
թույլատրում է նաև `https://preview.<դոմեն>` վերևի ցանկի յուրաքանչյուր դոմենի համար, և միայն դրանց համար. պիտակը միացվում է
ընթերցողի սեփական կապված ծառայությունների դոմեններին, երբեք ձեր պլագինի նշած դոմենին (պահված `www.`-ը նախ հեռացվում է)։
Յուրաքանչյուր գրառում մեկ DNS պիտակ է՝ 1-ից 63 փոքրատառ տառ, թիվ և ներքին գծիկ, առանց կետի և աստղանիշի, առավելագույնը 10,
առանց կրկնությունների. մնացած ամեն ինչ մերժվում է տեղադրման ժամանակ `PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID`-ով։ Այս
origin-ները նաև հղումների origin-ներ են։ Ավելի հին սերվերը անտեսում է այս դաշտը, ուստի նշեք `minHostVersion`, եթե ձեր
նախադիտումը կախված է դրանից։

**Ընդհանուր գոտում անվանված հոսթը հարևան անուն է։** Օպերատորը, որը յուրաքանչյուր ծառայությանը տալիս է մեկ պիտակ wildcard DNS
գրառումով և սերտիֆիկատով գոտում (`shop.sites.example.net`՝ `*.sites.example.net`-ի տակ), այդ գոտին նշում է «Համակարգի
կարգավորումներ → Հոսթինգ → Ընդհանուր գոտիներ»-ում։ `stage.shop.sites.example.net`-ը երկու մակարդակ խորն է, և wildcard-ը այն չի
ծածկում, ուստի այդպիսի դոմենի համար սերվերը շրջանակավորում է նաև հարևան `https://shop-stage.sites.example.net`-ը և ընդունում
այն որպես ծառայության կայք։ Անունը ինքներդ մի կազմեք. կարդացեք `PluginHostingCapabilities.SharedZones`-ը և կանչեք
`PluginCompanionHostnames.For(domain, "stage", zones)` (SDK 3.22.0, սերվեր 0.15.0), որը մնացած բոլոր դեպքերում տալիս է
`stage.<դոմեն>`, նույն անունը, որ ստուգում է սերվերը։

**Աղբյուր, որի մեջ ընթերցողն աշխատում է։** Աղբյուրը կարող է լինել ոչ միայն կայքի պատկեր, այլ, օրինակ, ընթերցողի սեփական կայքի
կառավարման վահանակը։ Նշեք `"interactive": true`, և շրջանակը կպահի էջի սեփական origin-ը (`allow-same-origin`), այնպես որ դրա սեսիան, պահոցը
և հարցումները կաշխատեն։ Այն կարող է ունենալ նաև `visibleWhen`՝ բլոկի պայմանը, և փոխարկիչում կլինի միայն քանի դեռ պայմանը կատարվում է (պայմանի չհաջողված կարդալը ոչինչ չի փոխում)՝

```json
{ "id": "admin", "label": "site.admin", "route": { "method": "get", "path": "/services/{serviceId}/site/admin-frame" }, "field": "url",
  "interactive": true, "visibleWhen": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "hasAdmin", "equals": true } }
```

Այդպիսի աղբյուրը երբեք առաջինը չէ և տարրեր չի ընտրում։ Դրա երթուղին կարդացվում է միայն երբ ընթերցողն ընտրում է այն, յուրաքանչյուր ընտրության
համար մեկ անգամ և երբեք բլոկի թարմացումից, ուստի այն կարող է պատասխանել մեկանգամյա մուտքի հղումով։ Հասցեի տողը ցույց է տալիս միայն origin-ը,
բացելու կոճակ չկա. նոր ներդիրն առաջարկեք `openUrlFrom`-ով գործողությամբ, քանի որ որոշ զննարկիչներ շրջանակի մեջ մուտք չեն թողնում։ Ձեր էջը
`frame-ancestors`-ում պետք է թույլատրի վահանակին և ուրիշ ոչ մեկին, իսկ դրա սեսիայի cookie-ն պետք է լինի `Secure; SameSite=None; Partitioned`։
Ավելի հին հոսթը մերժում է երկու անդամներն էլ, ուստի `minHostVersion`-ը դրեք `0.19.0`։ Այդպիսի աղբյուրի նշումը շրջանակի վերևում է, ոչ թե դրա վրա։

**Աղբյուրների խմբեր։** Երբ աղբյուրները երկու բան են ցույց տալիս, օրինակ՝ կայքը և դրա ադմինը, յուրաքանչյուրը գործող և նախադիտման տեսքով, ամեն
աղբյուրին տվեք `"group": { "id": "admin", "label": "site.admin" }`։ Այդ դեպքում ցանկն ընտրում է խումբը, իսկ կողքի փոխարկիչը ցույց է տալիս
այդ խմբի աղբյուրները. մյուս խումբը բացվում է նույն անունով աղբյուրի վրա, և ընթերցողը մնում է գործող կամ նախադիտման կողմում։
Խումբ ունի կա՛մ ամեն աղբյուր, կա՛մ ոչ մեկը, և խմբի մեկ id-ն ունի մեկ անուն։ Ավելի հին հոսթը մերժում է այս անդամը, ուստի
`minHostVersion`-ը դրեք `0.20.0`։

**Շրջանակը `sandbox="allow-scripts allow-forms"` է։** Սկրիպտները աշխատում են, բայց շրջանակն ունի անթափանց origin. կայքի սեփական cookie-ներ կամ
պահոց չկա, թռուցիկ պատուհաններ չկան, վերին նավիգացիա չկա, վահանակին հասանելիություն չկա։ Սեփական սեսիա պահանջող կայքը
այնտեղ կերևա որպես դուրս եկած, իսկ շրջանակավորումը մերժող կայքը (`X-Frame-Options`, `frame-ancestors`) մնում է դատարկ, ուստի ուղարկեք
ձեր preview-ն առանց այդ վերնագրերի։

Մշակողի համակարգչում `docker/.env`-ում `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN=http://localhost:8088` (dev compose ֆայլը այն կապում է
`PluginPreview__DevelopmentHttpOrigins__0`-ին, իսկ `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN_2`-ը՝ `__1`-ին, երկրորդ հասցեի համար.
դատարկը նշանակում է ոչինչ) թույլ է տալիս ճիշտ `http` origin loopback հոսթի վրա։ Development միջավայրից դուրս սերվերը հրաժարվում է գործարկվել, եթե սա սահմանված է։

## Զրույցի իրադարձություններ {#chat-events}

Պահանջում է SDK 3.2.0 կամ ավելի նոր։ `chat` բլոկի հոսքային երթուղին կարող է ուղարկել այս իրադարձությունները (`PluginChatEvents`) պատասխանի
տեքստի կողքին, որպեսզի ընթերցողը տեսնի, թե ինչ է պատահել, առանց այն պարբերության մեջ կարդալու։ Տեքստը պարզ է և արդեն ընթերցողի
լեզվով։ `error`-ը և `done`-ը մնում են սերվերին։ Հենց պատասխանի տեքստը (`delta`, `message`, `history`-ի օգնականի տող) կարող է
օգտագործել Markdown-ի փոքր ենթաբազմություն՝ պարբերություններ, `#` վերնագրեր, `-` և `1.` ցանկեր, պարսպապատ կոդ, `**թավ**`, `*շեղ*` և
`` `code` ``։ HTML-ը և Markdown հղումները դրանում մնում են պարզ տեքստ. հղումն ուղարկեք `link` իրադարձությամբ։

Բլոկն ինքը ընդունում է `send` (հոսքային `post` երթուղի) և, ըստ ցանկության, `history` (`get` երթուղի, որը պատասխանում է `{ "role": "user" | "assistant", "text", "links"? }` տողերով), `placeholder`, `maxLength` (ամենաերկար հաղորդագրությունը), `assistant` (`{ "label" }`, անունը, որով ստորագրվում է յուրաքանչյուր պատասխան՝ պլագինի պատկերակի կողքին (`icon`-ը մանիֆեստում) կամ ընդհանուր նշանի, եթե պատկերակ չկա), `intro` (`{ "title", "text" }`) և `suggestions` (`[{ "label", "text"? }]`). դատարկ զրույցը ցույց է տալիս ներածությունն ու առաջարկները, իսկ առաջարկը սեղմելիս ուղարկվում է նրա `text`-ը, իսկ առանց դրա՝ `label`-ը։ `refresh`-ը թվարկում է այն բլոկների id-ները, որոնք վահանակը նորից կարդում է քայլի ավարտից հետո՝ հաջող թե ոչ։ Ստորև բերված իրադարձություններից բացի՝ `status`-ը (`{ "text" }`) ասում է, թե հիմա ինչ եք անում, և երևում է պատասխանի ներսում, քանի դեռ այն գրվում է, իսկ `link`-ը (`{ "text", "url" }`) պատասխանին կցում է հղում՝ հղման բլոկի կանոնով. `url`-ը կա՛մ հոսթի նկատմամբ հարաբերական ուղի է (մեկ առաջատար `/`, երբեք `//`, երբեք `/api` կամ դրա տակ որևէ բան, առանց հակադարձ գծի և կառավարող նիշերի), կա՛մ բացարձակ `https` հասցե՝ առանց օգտատիրոջ տվյալների, էջի թույլատրելի ծագումներից մեկի վրա (`externalOrigins`, իսկ հաճախորդի վահանակում՝ նաև ընթերցողի սեփական կապված ծառայությունների `https` ծագումները)։ Ցանկացած այլ հասցե (`http:`, `javascript:`, արձանագրության նկատմամբ հարաբերական կամ այլ ծագում) ստուգվում է իրադարձության ստացման պահին, և հղումը բաց է թողնվում, իսկ պատասխանի տեքստը մնում է։ Վահանակը պահում է ընթերցողի մուտքագրածը ներդիրում, մինչև պատասխան գա, և տեքստը վերադարձնում է դաշտ, եթե ուղարկումը պատասխան չի ստացել։

```json
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "running" } }
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "done" } }
{ "event": "result", "data": { "tone": "success", "title": "Published", "text": "Your site is live.", "actions": [
  { "label": "Open site", "href": "https://example.com/" },
  { "label": "Roll back", "route": { "method": "post", "path": "/services/{serviceId}/site/rollback" }, "confirm": "Roll back?" } ] } }
{ "event": "issue", "data": { "text": "The build failed: the theme is missing." } }
```

- `step`-ը պատասխանի ցանկի մեկ տողն է. նրա `id`-ն (կամ `label`-ը՝ առանց `id`-ի) նորից ուղարկելը թարմացնում է տողը։
  `state`-ը `running`, `done` կամ `failed` է։
- `result`-ը քարտ է։ `tone`-ը `info` է (լռելյայն), `success`, `warning` կամ `danger`. պետք է լինի `title`-ից և `text`-ից առնվազն մեկը։
  Առավելագույնը 5 `actions`, յուրաքանչյուրը `label`-ով և ճիշտ մեկով՝ `route` (ձեր սեփականներից մեկը, կանչվում է սերվերի միջոցով, ուստի
  չհայտարարված երթուղին կամ բացակայող իրավասությունը սովորականի պես մերժվում է) կամ `href` (link բլոկի կանոնով)։
  Քարտը մնում է զրույցում այն բանից հետո էլ, երբ այն, ինչ առաջարկում է, փոխվել է, ուստի գործողությունը կարող է կրել `visibleWhen`՝ նույն
  պայմանը, ինչ ունի տեսքի բլոկը, միայն թե իրադարձությունը արժեքների ցանկը գրում է `equalsAny` (C# record-ը չի կարող ունենալ
  `equals` անունով անդամ)՝ `{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "publishVersion",
  "equalsAny": [5] }`։ Երթուղին ձեր սեփական `GET` երթուղին է, որը էջը կարող է լրացնել, `field`-ը՝ կետերով ուղի, իսկ
  `equalsAny`-ը՝ մեկից 20 տող, թիվ, բուլյան արժեք կամ `null`. գործողությունը ցուցադրվում է միայն այնքան ժամանակ, քանի դեռ դաշտը խիստ հավասար է դրանցից
  մեկին։ Վահանակը կարդում է այն քարտը նկարելիս և կրկին ամեն անգամ, երբ զրույցի `refresh`-ում նշված բլոկը նորից
  կարդացվում է (քայլից հետո և քարտի գործողությունից հետո), և գործողությունը թաքցնում է կարդալու ընթացքում, երբ ընթերցումը ձախողվում է և
  երբ պայմանը չի կատարվում։ Այն կիրառվում է երթուղու, `href`-ի և `resend` գործողության վրա հավասարապես։ Առանց դրա գործողությունը
  միշտ ցուցադրվում է։ Վահանակի չկարդացած պայմանը գործողությունը հանում է, քանի որ թաքնվելու համար նախատեսված կոճակը երբեք չպետք է ցուցադրվի։
  Կանչը ընթացիկ է արդյոք, միևնույն է որոշում է ձեր երթուղին. պայմանը քաղաքավարություն է ընթերցողի նկատմամբ, ոչ թե ստուգում։
  Առանց տեսանելի գործողության մնացած տողը նույնպես թաքցվում է։
- `issue`-ն ձեր սեփական ձախողումն է, վտանգի երանգով։ Հոսքը շարունակվում է. ավարտեք այն, երբ պատրաստ եք։

Վահանակը անտեսում է իրադարձությունը, որը չի կարող կարդալ։ **Stop**-ը չեղարկում է հոսքը. ձեր թվարկիչի թոքենը գործարկվում է (`EnumeratorCancellation`)
և այլևս ոչինչ չի ուղարկվում։ Stop-ը ոչինչ չի հետարկում, ուստի հետևեք թոքենին և ձեր սեփական աշխատանքը թողեք հետևողական վիճակում։

## Ինչպես դարձնել պլագինը ապաբեռնվող {#unloadable}

Host-ը յուրաքանչյուր պլագին բեռնում է իր առանձին ապաբեռնվող `AssemblyLoadContext`-ում։ Երբ ադմինիստրատորը թարմացնում
կամ հեռացնում է պլագինը, host-ը սպասում է նրա կանչերի ավարտին (արդեն աշխատող կանչերին տրվում է `Plugins__DrainSeconds`
վայրկյան), թողնում է օրինակը և ապաբեռնում է կոնտեքստը, ուստի նոր տարբերակը կարելի է բեռնել առանց սերվերը
վերագործարկելու։ .NET-ը կոնտեքստն ապաբեռնում է միայն այն դեպքում, երբ դրսից ոչինչ այլևս չի հղվում նրա տիպերին, ուստի
որևէ բանից կառչած պլագինը հին տարբերակը թողնում է հիշողության մեջ, և host-ին մնում է վերադառնալ վերագործարկմանը։
Որպեսզի պլագինը մնա ապաբեռնվող.

- **Host-ի օբյեկտների վրա ստատիկ հղումներ չկան, որոնք ապրում են կանչից երկար։** Host-ի ծառայությունները, SDK-ի
  կոնտեքստի օբյեկտները, logger-ները, `HttpClient` օրինակները, delegate-ները և առաջադրանքները մի պահեք `static`
  դաշտերում, ստատիկ իրադարձություններում և singleton-ներում։ Անհրաժեշտը վերցրեք կոնստրուկտորից կամ կանչից և բաց
  թողեք, երբ կանչն ավարտվում է։
- **Կանչից հետո թողնված թելեր կամ ժամանակաչափեր չկան։** Մի գործարկեք `Thread`, `Timer`, `Task.Run` ցիկլ կամ ֆոնային
  `Task`, որ ապրում է կանչից երկար, և ոչինչ մի թողեք գրանցված host-ի իրադարձության կամ գլոբալ օբյեկտի վրա
  (ներառյալ `AppDomain`, `ThreadPool` և `Console` hook-երը)։ Կանգնեցրեք այն, ինչ գործարկել եք, և հաշվի առեք չեղարկման
  նշանը (cancellation token)։
- **Օրինակի ազատումից հետո ոչինչ կենդանի մի պահեք։** `Dispose`-ը (կամ `DisposeAsync`-ը) պետք է ազատի այն ամենը, ինչ
  ստեղծել է օրինակը. հանի մշակիչների բաժանորդագրությունները, չեղարկի և սպասի սեփական աշխատանքին, փակի կապերը և
  մաքրի ստատիկ վիճակում գտնվող քեշերը։
- **Երբեք մի ներառեք `Hostpanel.Sdk.dll`-ը փաթեթում։** Պլագինը պետք է օգտագործի SDK-ն, որն արդեն բեռնել է host-ը։
  Սեփական պատճենով փաթեթը մերժվում է, իսկ SDK տիպերի երկրորդ պատճենը պլագինը նաև կկապեր հին բեռնման կոնտեքստին։

Ապաբեռնման ոչ ենթակա պլագինը միևնույնն է աշխատում է։ Այդ դեպքում host-ը թարմացումը կիրառում է՝ վերագործարկելով ինքն իրեն, և
ադմինիստրատորը կարող է օգտագործել **Վերագործարկել հիմա**՝ չկիրառված փոփոխության համար։ Դեպքերը, երբ վերագործարկումը միշտ պետք է (պլագինի id,
որը երբեք չի բեռնվել, hosted պլագին, փոխված պլագինի տեսակ կամ endpoints հնարավորություն, ժամկետանց սպասում), թվարկված
են [Պլագինի փոփոխության կիրառում առանց կոնսոլի](../payments/plugins.md#applying-a-plugin-change) բաժնում։

## Փաթեթավորում {#package-it}

Թղթապանակի կառուցվածքը ZIP-ի ներսում՝

```
plugin.json                                ← at the root
MyCompany.Hostpanel.Plugins.MyGateway.dll  ← your assembly
plugin.sig                                 ← signature file (required on production servers)
```

**Assembly-ի անվանում։** `Innovayse.Hostpanel.` նախածանցը պատկանում է սերվերին, ուստի այդ նախածանցով DLL պարունակող փաթեթը մերժվում է։ Միակ բացառությունը
`Innovayse.Hostpanel.Plugins.<Name>` պլագինի namespace-ն է (օրինակ՝ `Innovayse.Hostpanel.Plugins.Stripe.dll`), որով անվանվում են պաշտոնական պլագինները և որը փաթեթում միշտ թույլատրված է։ `Plugins`-ից հետո կետը սահմանն է. `Innovayse.Hostpanel.PluginsX.dll`-ը և `Innovayse.Hostpanel.Plugins.dll`-ը դեռ սերվերի անուններ են և մերժվում են։ Սերվերի ոչ մի assembly երբեք չի անվանվում պլագինի namespace-ի տակ (դա պահպանում է ճարտարապետական թեստը), ուստի պլագինը երբեք չի կարող ստվերել որևէ մեկը։ Երրորդ կողմի պլագինները պահում են իրենց սեփական նախածանցը, օրինակ՝ `MyCompany.MyGateway`։

**Մի ներառեք** SDK assembly-ն (`Hostpanel.Sdk.dll`) կամ ցանկացած assembly, որը սերվերն արդեն տրամադրում է։ Սերվերը մերժում է սերվերի assembly պարունակող փաթեթները (`PLUGIN_HOST_ASSEMBLY_REFUSED`)։ Ձեր assembly-ներին տվեք անուններ, որոնք ոչ մի այլ պլագին չի օգտագործում. փաթեթը նաև մերժվում է (`PLUGIN_ASSEMBLY_CONFLICT`), երբ նրա DLL կամ EXE ֆայլերից որևէ մեկի անունը, տառաչափը անտեսելով, արդեն առաքվում է մեկ այլ տեղադրված կամ պատրաստված պլագինի կողմից, քանի որ բեռնիչը երկու պլագինն էլ կկապեր մեկ պատճենի հետ։ Կանոնը վերաբերում է փաթեթի յուրաքանչյուր DLL-ի, ներառյալ ընդհանուր երրորդ կողմի գրադարանները (JSON կամ HTTP գրադարան, որը երկու պլագին էլ առաքում են, հաշվվում է). եթե մեկ այլ տեղադրված պլագին արդեն առաքում է այդ անունով գրադարան, ընտրեք այլ assembly անուն կամ գրադարանը միավորեք ձեր սեփական assembly-ի մեջ։ Նույն պլագինի `id`-ի թարմացումը երբեք չի հակասում ինքն իր հետ։ Կրկնվող պլագինի `id`-ն գործարկման ժամանակ բաց է թողնվում առանց սխալի. առաջինը բեռնված տարբերակը հաղթում է (ներկառուցված պլագինները բեռնվում են վերբեռնվածներից առաջ)։

### Ստորագրեք փաթեթը {#sign-the-package}

Development և Testing միջավայրերից դուրս բեռնվող փաթեթները պետք է ստորագրված լինեն։ Ստորագրության ստուգումները բաց թողնելու համար ադմինի վահանակում բացեք **Հավելումներ**, անցեք **Կարգավորումներ** ներդիրին և միացրեք **Թույլատրել ստորագրություն չունեցող պլագիններ**։ `PluginSigner` գործիքը Hostpanel պահոցի մաս է (`backend/tools/Innovayse.Hostpanel.PluginSigner`), ոչ թե SDK-ի։ Գործարկեք այն **չփաթեթավորված թղթապանակի** վրա՝ ZIP անելուց առաջ։ Գործիքը ստորագրության ձևաչափի համար օգտագործում է `Hostpanel.Sdk.Packaging` (3.1.0), ուստի նրա գրած ստորագրությունը ստուգվում է նույն կոդով, որով տեղադրում է սերվերը, և ձեր pipeline-ը կարող է այդ փաթեթից կանչել `PluginSigner` և `PluginSignatureValidator`՝ թողարկումից առաջ ստորագրված թղթապանակը ստուգելու համար։

Ստեղծեք բանալիների զույգ։ Բանալու ֆայլը base64-ով կոդավորված գաղտնի բանալի է. պահեք այն ցանկացած git աշխատանքային ծառից դուրս (եթե բանալու ֆայլը դրա ներսում է, գործիքը հրաժարվում է ստորագրել)՝

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen my-key.key
```

Ստորագրեք պլագինի թղթապանակը՝

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- sign ./MyCompany.Hostpanel.Plugins.MyGateway my-key.key my-key-id
```

Սա թղթապանակում գրում է `plugin.sig`։ Ստորագրելուց հետո թղթապանակը դարձրեք ZIP։

Օպերատորը պետք է համապատասխան հանրային բանալին ավելացնի իր տեղակայման միջավայրի `PluginSigning:OperatorKeys`-ում, այլապես փաթեթը կմերժվի `PLUGIN_SIGNATURE_KEY_UNKNOWN` սխալով։ Պլագինը թարմացնելիս նոր թղթապանակը նորից ստորագրեք՝ նախքան կրկին ZIP անելը. թարմացումը նորից ստուգում է ստորագրությունը, և սերվերը կմերժի հնացած կամ բացակայող `plugin.sig`-ը։

## Թեստավորում {#test-it}

Գրեք ձեր վճարային համակարգի unit թեստերը՝ կեղծ HTTP հաճախորդի դեմ, որպեսզի ոչ մի թեստ իրական վճարային մատակարար չպահանջի։

Ձեռքով ամբողջական թեստի համար՝

<Steps>
<li>

Գործարկեք Hostpanel-ի լոկալ միջավայրը (տես [Լոկալ մշակում](/hy/developers/local-dev))։

</li>
<li>

Կառուցեք ձեր դասերի գրադարանը Release ռեժիմով, ստորագրեք ելքային թղթապանակը `PluginSigner`-ով, դարձրեք ZIP և վերբեռնեք ZIP-ը Պլագիններ էջի Տեղադրված ներդիրի **Վերբեռնել պլագին** կոճակով։ Development և Testing միջավայրերում ստորագրություն չունեցող փաթեթները բեռնվում են առանց որևէ անջատիչի։ Մյուս սերվերների վրա ադմինի վահանակում բացեք **Հավելումներ**, անցեք **Կարգավորումներ** ներդիրին և ստորագրության ստուգումը բաց թողնելու համար միացրեք **Թույլատրել ստորագրություն չունեցող պլագիններ**։

</li>
<li>

Վերագործարկեք սերվերը «Անհրաժեշտ է վերագործարկում» վերնագրից։

</li>
<li>

Բացեք **Ինտեգրացիաներ**, գտեք ձեր պլագինի քարտը, սեղմեք **Կարգավորել →**, մուտքագրեք փորձնական տվյալները, պահպանեք և միացրեք։

</li>
<li>

Ստեղծեք փորձնական հաճախորդ, կազմեք հաշիվ-ապրանքագիր և վճարեք այն։ Համոզվեք, որ վճարումը երևում է **Դարպասի գործարքների մատյանում**։ Եթե ստորագրության ստուգումը ձախողվի, վերբեռնումը մերժվում է `PLUGIN_UNSIGNED` սխալով։

</li>
</Steps>

## Կիսվեք պլագինով {#share-it}

Օգտագործեք իմաստային տարբերակավորում (`major.minor.patch`)։ Ավելացրեք փոփոխությունների մատյան, որպեսզի օպերատորները իմանան, թե ինչ է փոխվել։ Օպերատորները տեղադրում են Պլագինների կառավարիչով՝ ZIP-ը վերբեռնելով։

<Callout type="danger">
Երբեք մի տեղադրեք իրական մուտքային տվյալներ (API բանալիներ, գաղտնիքներ) սքրինշոթի, issue-ի կամ pull request-ի մեջ։ Օգտագործեք փորձնական տվյալներ կամ թաքցրեք դրանք։
</Callout>
