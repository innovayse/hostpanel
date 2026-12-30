---
title: Написание плагина
description: "Как написать плагин Hostpanel как библиотеку классов .NET на основе SDK: платёжные плагины и плагины провижининга, манифест plugin.json, упаковка и тесты."
keywords: "написание плагина, hostpanel sdk, платёжный плагин, плагин провижининга, манифест плагина"
---

# Написание плагина {#write-a-plugin}

Плагин представляет собой библиотеку классов .NET, которая ссылается на SDK Hostpanel и добавляет платёжный шлюз, модуль провижининга, регистратора доменов или другую возможность. Плагин никогда не ссылается на хост Hostpanel напрямую, только на SDK.

## Прежде чем начать {#before-you-start}

Проект SDK лежит в репозитории по пути `backend/src/Hostpanel.Sdk`. Сошлитесь на него из своей библиотеки классов или сошлитесь напрямую на собранный `Hostpanel.Sdk.dll`. Это руководство написано для Hostpanel.Sdk 3.18.0, версии, которую поставляет этот выпуск. Собирайте плагин с версией 3.x, не новее версии хоста: пакет, собранный со старой основной версией SDK, отклоняется с `PLUGIN_SDK_ASSEMBLY_OUTDATED`, а пакет, у которого `sdkPackageVersion` новее SDK хоста, отклоняется с `PLUGIN_SDK_NEWER_THAN_HOST`. Репозиторий SDK также публикует второй пакет, `Hostpanel.Sdk.Packaging`, версия которого меняется вместе с SDK (3.18.0). В нём собраны проверки, которые хост выполняет над пакетом, поэтому вы можете запустить их на своей сборке до загрузки: формат подписи и её проверка, правила идентификатора и версии плагина, зарезервированные имена сборок, лимиты архива и проверки путей, проверка значка и структурные правила манифеста. Ссылайтесь на него только из инструментов сборки или релиза, никогда из самой сборки плагина. Плагины, опубликованные на [маркетплейсе плагинов](https://plugins-hostpanel.innovayse.com), каждый в отдельном репозитории `hostpanel-<name>`, служат эталонными реализациями; прочитайте их код, прежде чем писать свой.

### Имя проекта {#name-the-project}

Называйте проект плагина `<Company>.Hostpanel.Plugins.<Name>`: так принято по соглашению .NET для плагинов `<Company>.<Product>.<Type>.<Name>` (как в `Serilog.Sinks.Console`). Проект, его папка, его сборка и корневое пространство имён носят это имя, а тестовый проект добавляет `.Tests`. Собственные плагины Innovayse называются `Innovayse.Hostpanel.Plugins.<Name>`, тесты лежат в `Innovayse.Hostpanel.Plugins.<Name>.Tests`, и каждый плагин находится в отдельном репозитории с именем `hostpanel-<name>`.

`id` плагина в `plugin.json` не входит в имя и никогда не меняется при переименовании проекта: хост связывает с ним сохранённые настройки и данные плагина.

## Типы плагинов {#plugin-types}

Перечисление `PluginType` определяет, чем может быть плагин:

| Тип | Значение | Рассматривается в этом руководстве |
|------|-------|-----------------------|
| `Provisioning` | 0 | Да, см. ниже |
| `Payment` | 1 | Да, см. ниже |
| `Registrar` | 2 | Да: см. «Плагины регистратора» |
| `Identity` | 3 | Только перечислен |
| `Fulfilment` | 4 | Только перечислен |
| `Hosted` | 5 | Только перечислен |
| `App` | 6 | Только перечислен |

## Платёжный плагин {#a-payment-plugin}

Наследуйте `PaymentGatewayBase` и реализуйте `IPaymentPlugin` из `Hostpanel.Sdk.Plugins.Payment`.

### Обязательные члены {#required-members}

| Член | Описание |
|--------|-------------|
| `string CurrencyCode` | Числовой код валюты по ISO 4217, в которой проводит расчёты этот шлюз (например, `"840"` для USD, `"051"` для AMD) |
| `Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)` | Начать платёжную сессию и вернуть URL перенаправления |
| `Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)` | Опросить шлюз о текущем состоянии |
| `Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)` | Выполнить возврат; вернуть ссылку шлюза на возврат |

### Типы {#types}

Свойства **`PaymentInstruction`**: `OrderNumber`, `AmountMinor`, `ReturnUrl`, `Description`, `Language`, `SavePaymentMethod` (SDK 3.5.0 или новее, по умолчанию `false`).

Свойства **`PaymentSession`**: `GatewayOrderId`, `RedirectUrl`, `FormPost` и `Kind` (`PaymentSessionKind`; SDK 3.7.0 или новее, по умолчанию `Redirect`). См. [Выбор вида сессии](#session-kinds).

Свойства **`GatewayPaymentStatus`**: `State` (`GatewayPaymentState`), `TransactionId`, `RawStatus`, `AmountMinor`, `Currency` (числовой код ISO 4217), `SavedMethod` (SDK 3.5.0 или новее, по умолчанию `null`).

У `AcceptsCurrency(string currencyNumeric)` есть реализация по умолчанию, которая сравнивает с `CurrencyCode`; переопределяйте её, только когда шлюз принимает валюты, отличные от валюты расчётов.

Перечисление **`GatewayPaymentState`**: `Pending` (0), `Paid` (1), `Declined` (2), `Reversed` (3). Возвращайте `Reversed` только когда сам шлюз сообщает, что платёж, ранее отмеченный как оплаченный, был отозван (не прошёл после подтверждения или плательщик его оспорил); возврат, отмена или неизвестная сессия остаются `Declined`. Для платежа, который хост не записывал, `Reversed` читается как `Declined`.

### Выбор вида сессии {#session-kinds}

`CreatePaymentAsync` возвращает `PaymentSession`, и сессия относится ровно к одному `PaymentSessionKind` (для отправки формы и шага в браузере нужен SDK 3.7.0 или новее):

| Вид | Когда | Что заполняет плагин | Что делает хост |
|-----|-------|----------------------|-----------------|
| `Redirect` | у шлюза есть размещённая страница, которая открывается обычным GET (по умолчанию) | `RedirectUrl` | отправляет плательщика по адресу; читает статус, когда плательщик возвращается |
| `FormPost` | размещённая страница открывается POST-запросом с токеном или другими полями | `FormPost` (адрес и поля) | собирает форму и отправляет её за плательщика |
| `BrowserStep` | плательщик проходит шаг в браузере (поле карты, которое выдаёт nonce), прежде чем платёж можно списать | `RedirectUrl` (страница шага) и `Kind` | отправляет плательщика на страницу, ждёт запрос возврата, передаёт его параметры плагину и только потом читает статус |

Выбирайте перенаправление, когда шлюз его предлагает. Для **отправки формы** плагин только описывает форму: хост применяет правила `PaymentFormPost` и `PaymentFormPostLimits` (абсолютный адрес `https` без данных пользователя и переводов строк, не больше 64 полей, имена до 128 и значения до 8192 символов, адрес до 2048), собирает форму, задавая имена и значения как свойства, а не как разметку, и отправляет её. Форма, нарушающая правило, считается неудачным платежом: в счёте ничего не сохраняется, а если плагин реализует `IPaymentCancelPlugin`, только что зарегистрированный заказ отменяется.

### Завершение платежа по запросу возврата {#payment-return}

Плагин, который отвечает `BrowserStep` или которому нужно значение, известное только браузеру плательщика при возврате (идентификатор плательщика в адресе возврата), реализует `IPaymentReturnPlugin` рядом с `IPaymentPlugin` и указывает `paymentReturn` в `capabilities`. Сессия `BrowserStep` от плагина без этого интерфейса считается неудачным платежом.

Плательщик возвращается на страницу результата панели, которая отправляет хосту остальные параметры строки запроса. Затем хост вызывает `CompleteAsync(gatewayOrderId, returnParameters, ct)` и после него `GetStatusAsync`; что сообщить плательщику, решает статус, а не значение, которое вернул `CompleteAsync`. Хост выбирает, какие имена попадут к плагину, и соблюдает `PaymentReturnLimits`: имена сравниваются по порядковому значению, при повторе имени побеждает первое значение, а набор из более чем 32 параметров, с именем длиннее 64 символов или значением длиннее 2048 символов отклоняется с кодом 400 до вызова плагина, поэтому плагин никогда не видит часть набора. Учётные данные, cookie и заголовки не передаются. Значения приходят из браузера плательщика, поэтому проверяйте их у шлюза и никогда не доверяйте им сумму или заказ. Маршрут, на который страница результата отправляет их для заказа (`POST /api/orders/{id}/gateway-payment/complete`), анонимный, потому что у гостевого оформления нет входа: его защищает только платёжный токен заказа, и любой, у кого он есть, может отправить любые имена и значения. Поэтому плагин обязан проверить у шлюза каждое значение, на основании которого действует, и считать пришедшее лишь утверждением. `CompleteAsync` вызывается снова, если плательщик возвращается дважды, поэтому он должен быть идемпотентным. Для уже оплаченного счёта он не вызывается, как и задачей сверки, которая только читает статус. Если плагин выбрасывает исключение, статус не читается, и плательщику сообщают, что шлюз недоступен; задача сверки позже проведёт платёж, если шлюз его принял.

### Сохранение способа оплаты плательщика вместе с платежом {#save-payment-method}

Платёжный плагин, который реализует `IStoredCredentialPlugin` и объявляет возможность `storedCredentials`, может
сохранить способ оплаты, которым платит клиент, чтобы хост мог списывать с него позже. Нужен SDK 3.5.0 или новее.

Оформление заказа показывает такой плагин с `supportsStoredCredentials`, равным `true`, и предлагает вошедшему клиенту
флажок «сохранить карту» с текстом согласия. Когда клиент ставит флажок, хост сначала убеждается, что клиент шлюза
существует (`EnsureCustomerAsync`), затем регистрирует платёж с `PaymentInstruction.SavePaymentMethod`, равным `true`, и
записывает согласие клиента на этот платёж вместе с версией текста, адресом и браузером запроса. Плагин отправляет вместе
с платежом собственный запрос шлюза «сохранить этот способ».

Когда `GetStatusAsync` читает платёж как `Paid`, он возвращает сохранённый способ в `GatewayPaymentStatus.SavedMethod`. Это
тот же `SavedMethod`, который возвращает `ListMethodsAsync`, поэтому позже способ списывается так же. Хост привязывает его
к согласию этого платежа в том же сохранении, которое проводит счёт, и способ появляется среди сохранённых способов клиента.

- Возвращайте `SavedMethod` только в состоянии `Paid` и один и тот же способ при каждом чтении одного платежа.
- Плагин, не поддерживающий флаг, игнорирует его и не возвращает способ. Хост считает это «не сохранено», а не ошибкой платежа.
- Просить сохранить способ может вошедший клиент счёта, а связанный с аккаунтом пользователь только с правом просматривать и оплачивать счета. Гостевое оформление оплачивается как раньше, без этой возможности.
- Возвращайте сохранённый способ и из `ListMethodsAsync` для этого клиента шлюза: хост берёт марку, последние четыре цифры и срок из этого списка, а привязанный способ, которого в списке нет, показывает как недоступный.

### Чтение настроек {#reading-settings}

Вызовите `GetConfig(key)` (из `PaymentGatewayBase`), чтобы прочитать настройку. Настройки хранятся как `integration:{pluginId}:{key}` в конфигурации приложения и записываются страницей «Интеграции» панели администратора.

```csharp
public string? GetBaseUrl() => GetConfig("gateway_url");
```

Настройка с `default` в `plugin.json` читается как это значение, пока администратор не сохранит своё; сохранённое пустое значение тоже возвращает к нему. Значение по умолчанию также выполняет `required`, а форма администратора показывает его в поле. Значение по умолчанию секрета в панель никогда не отправляется.

### Перенаправления в HTTP-клиенте плагина {#http-redirects}

Хост не следует за перенаправлениями ни в одном HTTP-клиенте, который он передаёт плагину: ни в клиенте с именем идентификатора плагина, ни в безымянном клиенте фабрики. Ответ 3xx доходит до плагина как есть, вместе с заголовком `Location`, потому что клиент, следующий за ним, повторно отправил бы заголовок авторизации плагина, а для некоторых обработчиков и тело запроса, по любому адресу, который назван в ответе. Решайте сами: отправляйте ключ или токен только тому хосту, для которого вы построили адрес, а если ответ называет новый адрес, проверьте его схему, хост и порт (и что это `https`), прежде чем отправлять на него запрос, и снова с учётными данными только если они совпадают. Это правило SDK 3.7.0; `PluginHttpContract.AssertRedirectIsNotFollowedAsync` проверяет его в собственных тестах плагина.

### Сохранение данных между вызовами {#keeping-data-between-calls}

`CreatePaymentAsync`, `GetStatusAsync` и `RefundAsync` являются отдельными вызовами, и шлюзу может понадобиться в следующем то, что было в предыдущем (идентификатор заказа, курсор). Примите `IPluginStore` в конструкторе плагина рядом с `IConfiguration`, которую передаёт хост:

```csharp
public MyGateway(IConfiguration configuration, IPluginStore store) : base(configuration)
{
    _store = store;
}
```

Хост предоставляет его при активации плагина. Оно общее для плагина: привязано к идентификатору вашего плагина и ни к какому клиенту, с теми же правилами ключей и ограничениями размера, что и `call.Store`, и удаляется вместе с данными плагина, когда плагин удалён и его данные очищены. Оно никогда не дотягивается до значений другого плагина или значений какого-либо клиента; данные об одном клиенте относятся к `call.Store`, который привязан к клиенту вызова. Хранилище содержит те же данные, что и хранилище вызова администратора вне какого-либо клиента.

### Пример {#example}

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

## Плагин провижининга {#a-provisioning-plugin}

Для панели хостинга реализуйте `IProvisioningPanelPlugin` из `Hostpanel.Sdk.Plugins.Provisioning` (добавьте `IProvisioningPanelLoginPlugin`, чтобы выдавать данные для входа в аккаунт), объявите возможность `provisioningPanel` и перечислите `serverModules` панели в манифесте. Что вызывает хост и как он читает каждый ответ, описано в разделе [Плагины панели хостинга](#hosting-panel-plugins); проверки `ProvisioningContract` из SDK стоит включить в ваши тесты.

## Манифест (`plugin.json`) {#the-manifest-plugin-json}

В корне каждого ZIP-архива плагина должен лежать `plugin.json`.

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Уникальный идентификатор: строчные буквы, цифры и дефисы, не более 64 символов. Должен оставаться неизменным между версиями.' },
  { name: 'name', type: 'string', default: '', description: 'Отображаемое имя в менеджере плагинов и в разделе «Интеграции».' },
  { name: 'version', type: 'string', default: '', description: 'Строка семантической версии, например 1.0.0.' },
  { name: 'author', type: 'string', default: '', description: 'Имя автора, которое показывается на карточке плагина.' },
  { name: 'description', type: 'string', default: '', description: 'Однострочное описание, которое показывается на карточке плагина.' },
  { name: 'type', type: 'string', default: '', description: 'Тип плагина: Payment, Provisioning, Registrar, Identity, Fulfilment, Hosted или App.' },
  { name: 'category', type: 'string', default: '', description: 'Категория, по которой плагин группируется в менеджере плагинов.' },
  { name: 'color', type: 'string', default: '', description: 'Шестнадцатеричный цвет фона значка плагина, например #0369a1.' },
  { name: 'icon', type: 'string', default: '', description: 'Необязательное изображение плагина: путь внутри пакета к файлу SVG или PNG, например icon.svg или assets/icon.png. Строчные буквы, цифры, точка, дефис и подчёркивание, прямые слеши, без начального слеша и сегмента .., расширение .svg или .png, не более 256 КиБ. Если не указывать, показывается цветной блок с первой буквой плагина.' },
  { name: 'entryPoint', type: 'string', default: '', description: 'Полное имя класса, реализующего интерфейс плагина.' },
  { name: 'sdkVersion', type: 'string', default: '', description: 'Версия SDK в манифесте. Допустимое значение 1.0. Основная версия SDK сборки проверяется отдельно, и более старые основные версии отклоняются.' },
  { name: 'sdkPackageVersion', type: 'string', default: '', description: 'Версия пакета Hostpanel.Sdk, на которой собран плагин. Её пишет сборка Hostpanel.Sdk, не правьте вручную. Хост отклоняет загрузку или установку из реестра, если значение новее SDK хоста (PLUGIN_SDK_NEWER_THAN_HOST). minHostVersion не может быть ниже первого выпуска хоста с этим SDK.' },
  { name: 'showInIntegrations', type: 'boolean', default: 'false', description: 'Если true, плагин появляется карточкой на экране «Интеграции».' },
  { name: 'integrationsCategory', type: 'string', default: '', description: 'Заголовок категории, под которым карточка появляется на экране «Интеграции».' },
  { name: 'fields', type: 'array', default: '[]', description: 'Настройки, которые показываются на странице интеграции, по порядку.' }
]" />

Файл `icon` проверяется при установке плагина и ещё раз при его загрузке. Путь, выходящий за пределы пакета, отсутствующий файл (`PLUGIN_ICON_MISSING`), файл сверх лимита размера, `.png`, не являющийся PNG, и SVG, который не является корректным XML или содержит скрипт, `foreignObject`, атрибут обработчика события (`onload`, `onclick` и так далее), DOCTYPE или ссылку, выходящую за пределы изображения (`href`, не являющийся `#fragment`, `url(...)`, не являющийся `#fragment`, `@import`), отклоняются с `PLUGIN_ICON_INVALID`. Панель администратора показывает изображение там, где показывает цветной блок; хост отдаёт его по `GET /api/admin/plugins/{id}/icon` с `X-Content-Type-Options: nosniff` и политикой, блокирующей скрипты и любые загрузки.

Поля выше относятся к версии манифеста 1. Манифест без `manifestVersion` считается версией 1; хост принимает `1` и `2` и отклоняет любое другое значение (`PLUGIN_MANIFEST_VERSION_UNKNOWN`). `version` должна быть строгой версией `major.minor.patch`. Версия манифеста 2 (`"manifestVersion": 2`) добавляет члены ниже.

### Члены манифеста v2 {#manifest-v2-members}

<SettingTable :settings="[
  { name: 'manifestVersion', type: 'number', default: '1', description: 'Укажите 2, чтобы использовать члены ниже.' },
  { name: 'settings', type: 'array', default: '[]', description: 'Типизированные настройки, которые заполняет администратор. Заменяет fields; если settings пуст, хост преобразует fields в settings.' },
  { name: 'capabilities', type: 'string[]', default: '[]', description: 'Что умеет плагин; показывается без его активации. Известные имена: storedCredentials (платёжный плагин, который также реализует IStoredCredentialPlugin), paymentReturn (платёжный плагин, который также реализует IPaymentReturnPlugin, SDK 3.7.0 или новее), endpoints (класс плагина реализует IPluginEndpoints; плагин любого типа, который его объявляет, получает те же клиентские и административные маршруты, страницы, меню и слоты, что и плагин App, а также свои публичные обратные вызовы, см. раздел «Обратные вызовы извне»; плагин App обслуживается без такого объявления), tax, а также имена панелей хостинга, виртуальных серверов и регистраторов из раздела «Возможности (capabilities)». Должно согласовываться с интерфейсами, которые класс действительно реализует.' },
  { name: 'hostAccess', type: 'string[]', default: '[]', description: 'Виды доступа к хостингу клиента, которые плагин запрашивает у хоста. Известные виды: ssh, websites, databases и serviceConnection (websites и databases требуют SDK 3.9.0 или новее, см. раздел о сайтах и базах данных на хостинге клиента; serviceConnection требует SDK 3.11.0 или новее, см. раздел о подключении к серверу услуги клиента). Страница «Плагины» панели администратора показывает каждый объявленный плагином вид. Вид sales (SDK 3.24.0, хост 0.23.0) позволяет плагину продавать собственные продукты, см. «Продажа собственных продуктов».' },
  { name: 'locales', type: 'object', default: '{}', description: 'Тексты по коду языка, затем по ключу, например язык en с ключом menu.chat и текстом Chat. Ключ текста состоит минимум из двух частей, разделённых точкой, например menu.chat. Тексты en должны определять каждый ключ, который использует манифест.' },
  { name: 'api', type: 'object', default: '{}', description: 'Маршруты, которые хост перенаправляет плагину: api.client и api.admin, каждый со списком маршрутов.' },
  { name: 'ui', type: 'object', default: '{}', description: 'Что плагин добавляет в панели: ui.client и ui.admin (меню и страницы) и ui.slots (виджеты в слотах хоста).' },
  { name: 'sshAgentProfile', type: 'string', default: 'null', description: 'Идентификатор профиля SSH-агента ключей, который плагин панели хостинга поставляет в собственном пакете (нужен SDK 3.15.0 или новее и возможность provisioningPanel), например examplepanel. См. Профиль SSH-агента плагина панели хостинга. Идентификатор: строчные буквы и цифры, соединённые одиночными дефисами, не длиннее 32 символов; generic-linux принадлежит хосту, и его нельзя указать.' },
  { name: 'tags', type: 'string[]', default: '[]', description: 'Необязательные ключевые слова, по которым реестр плагинов помогает людям находить плагин. Требует SDK 3.3.0 или новее. Не более 10 тегов, каждый из 2-30 строчных букв, цифр и дефисов без начального #, без повторов. Неверный список отклоняется с PLUGIN_MANIFEST_TAGS_INVALID.' },
  { name: 'externalOrigins', type: 'string[]', default: '[]', description: 'Необязательно. Веб-origin (схема, хост и порт, например https://example.com или https://*.example.com), на которые блок ссылки (link) в представлении плагина может указывать абсолютным адресом https и которые блок предпросмотра (preview) может встраивать во фрейм (только чистый origin https). Не указывайте, если плагин ссылается только на сайты, размещённые на этой установке: см. раздел о ссылках на сайты читателя ниже.' },
  { name: 'frameSubdomains', type: 'string[]', default: '[]', description: 'Необязательно. Метки хостов (например preview), которые блок preview может встраивать под доменами собственных привязанных услуг читателя: preview с сайтом на example.com разрешает https://preview.example.com. Требует SDK 3.21.0 и хост 0.13.0 или новее. Не более 10, каждая — одна DNS-метка в нижнем регистре без точки и подстановочного знака, без повторов; неверный список отклоняется с PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID.' },
]" />

Теги представляют собой простые ключевые слова, которые записываются в манифесте так:

```json
"tags": ["billing", "card-payments", "invoices"]
```

Хост проверяет список при установке плагина и при его загрузке по тому же правилу, которое пакет `Hostpanel.Sdk.Packaging` применяет к вашей сборке: тег короче 2 или длиннее 30 символов, тег с заглавной буквой, пробелом, начальным `#` или любым символом, кроме букв, цифр и дефисов, повторяющийся тег или более 10 тегов отклоняется с `PLUGIN_MANIFEST_TAGS_INVALID`. Манифест без `tags` допустим.

### Поддерживаемые версии хоста и список изменений {#supported-host-versions-and-changelog}

Эти необязательные члены допустимы в манифесте любой версии. Требуется SDK 3.4.0 или новее.

<SettingTable :settings="[
  { name: 'minHostVersion', type: 'string', default: '', description: 'Самая ранняя версия Hostpanel, с которой работает плагин, строго в виде major.minor.patch, например 2.1.0. Не указывайте, если нижней границы нет.' },
  { name: 'maxHostVersion', type: 'string', default: '', description: 'Самая поздняя версия Hostpanel, с которой плагин заведомо работает, в том же формате и не ниже minHostVersion. Не указывайте, если верхней границы нет.' },
  { name: 'changelog', type: 'string', default: '', description: 'Краткий список изменений этой версии в Markdown, не более 4000 символов. Переносы строк сохраняются.' }
]" />

```json
"minHostVersion": "2.1.0",
"maxHostVersion": "2.9.0",
"changelog": "Adds refunds.
Fixes the renewal date."
```

Обе границы включительные и сравниваются по правилам семантических версий, поэтому предварительная версия, например `2.1.0-rc.1`, ниже `2.1.0`. Граница, которая не является допустимой версией, отклоняется с `PLUGIN_MANIFEST_HOST_VERSION_INVALID`, `minHostVersion` выше `maxHostVersion` отклоняется с `PLUGIN_MANIFEST_HOST_VERSION_RANGE_INVERTED`, а более длинный список изменений с `PLUGIN_MANIFEST_CHANGELOG_TOO_LONG`.

Когда администратор загружает пакет, панель администратора сначала показывает, что он запрашивает (каждый вид `hostAccess` и каждую возможность словами), список изменений и поддерживаемые версии, и устанавливает его только после подтверждения. Хост сравнивает диапазон со своей версией при любой установке: загрузке, установке из реестра и обновлении установленного плагина. Вне диапазона установка отклоняется с `PLUGIN_HOST_VERSION_OUT_OF_RANGE` (409), и ничего не распаковывается и не ставится в очередь.

Везде, где подпись, заголовок или описание могут быть текстом, пишите либо ключ из `locales`, либо простой текст. Значение, похожее на ключ (буквы, цифры, дефисы и подчёркивания в двух или более частях, разделённых точками), ищется в текстах `en` и отклоняется, если не определено (`PLUGIN_LABEL_KEY_MISSING`).

Каждая запись в `settings`:

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Ключ настройки, читаемый через GetConfig(key).' },
  { name: 'label', type: 'string', default: '', description: 'Текст, показываемый для настройки.' },
  { name: 'type', type: 'string', default: '', description: 'Вид поля ввода: Text, Url, Select, Secret, Number, Boolean или Textarea. Secret хранится в зашифрованном виде и никогда не возвращается при чтении.' },
  { name: 'required', type: 'boolean', default: 'false', description: 'Если true, настройку нужно заполнить, прежде чем плагин можно будет включить.' },
  { name: 'description', type: 'string', default: '', description: 'Справочный текст под настройкой.' },
  { name: 'default', type: 'string', default: '', description: 'Значение, которое используется, пока администратор не задаст своё. Всегда записывается как текст, например 30 или true.' },
  { name: 'placeholder', type: 'string', default: '', description: 'Подсказка в пустом поле ввода.' },
  { name: 'min', type: 'number', default: '', description: 'Наименьшее значение настройки Number.' },
  { name: 'max', type: 'number', default: '', description: 'Наибольшее значение настройки Number.' },
  { name: 'options', type: 'array', default: '[]', description: 'Варианты настройки Select, каждый вариант задан объектом с value (сохраняется) и label (показывается).' }
]" />

Каждая запись в `api.client` и `api.admin` описывает маршрут, который хост обслуживает по адресам `/api/client/plugins/{id}/...` и `/api/admin/plugins/{id}/ext/...`. Хост проверяет вход, разрешение вызывающего, CSRF и ограничение частоты запросов до запуска плагина:

<SettingTable :settings="[
  { name: 'method', type: 'string', default: '', description: 'Get, Post, Put, Patch или Delete.' },
  { name: 'path', type: 'string', default: '', description: 'Путь ниже префикса плагина: начальный слеш, затем строчные буквы, цифры, дефисы и подчёркивания либо сегменты {parameter}, например /invoices/{id}. Без пустого сегмента и сегмента ... Один и тот же метод и путь можно объявить один раз для каждой области.' },
  { name: 'permission', type: 'string', default: '', description: 'Только для клиентских маршрутов: имя клиентского разрешения или Any для любого вошедшего вызывающего. Маршрут администратора его не объявляет, потому что область администратора защищена одной политикой администратора (PLUGIN_ADMIN_PERMISSION_DECLARED).' },
  { name: 'rateLimit', type: 'string', default: 'Default', description: 'Политика ограничения частоты запросов: Default, Strict (дорогие или чувствительные маршруты, например отправка сообщений) или Heavy (редкая тяжёлая работа, например экспорт).' },
  { name: 'streaming', type: 'boolean', default: 'false', description: 'Если true, маршрут отвечает потоком server-sent events вместо одного ответа. Потоковый маршрут также подчиняется ограничению числа одновременных соединений.' }
]" />

В `ui.client` и `ui.admin` есть `menus` и `pages`. Каждая страница:

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Идентификатор страницы, уникальный в пределах области: от 1 до 64 строчных букв, цифр, дефисов и подчёркиваний, начинается с буквы или цифры.' },
  { name: 'path', type: 'string', default: '', description: 'Путь страницы ниже префикса плагина в панели, по тем же правилам, что и путь api.' },
  { name: 'title', type: 'string', default: '', description: 'Заголовок страницы.' },
  { name: 'view', type: 'string', default: '', description: 'Путь внутри пакета к документу представления, который описывает страницу. Хост отображает его собственными компонентами, поэтому в браузере не выполняется код плагина.' },
  { name: 'permission', type: 'string', default: '', description: 'Только для клиентских страниц: имя клиентского разрешения или Any. На странице администратора не допускается.' }
]" />

Каждая запись меню:

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Идентификатор записи, уникальный в пределах плагина.' },
  { name: 'label', type: 'string', default: '', description: 'Текст, показываемый в меню.' },
  { name: 'page', type: 'string', default: '', description: 'Идентификатор страницы той же области, которую открывает запись.' },
  { name: 'icon', type: 'string', default: '', description: 'Имя значка: от 1 до 64 строчных букв, цифр и дефисов. Не указывайте, чтобы использовать значок панели по умолчанию.' },
  { name: 'order', type: 'number', default: '0', description: 'Позиция в меню, меньшие значения идут первыми.' }
]" />

Каждая запись в `ui.slots` помещает виджет в слот, который предлагает хост. Список слотов версионируется; хост предлагает `client.dashboard.cards` (без контекста), `client.service.tabs` (ключ контекста `serviceId`), `admin.client.panels` (`clientId`) и `admin.service.panels` (`serviceId` и `clientId`). Слот, которого нет в списке, или ключ контекста, которого слот не предлагает, отклоняется.

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Идентификатор виджета, уникальный в пределах слота: строчные буквы, цифры, дефисы и подчёркивания.' },
  { name: 'slot', type: 'string', default: '', description: 'Идентификатор слота, один из четырёх выше.' },
  { name: 'view', type: 'string', default: '', description: 'Путь внутри пакета к документу представления, который описывает виджет.' },
  { name: 'title', type: 'string', default: '', description: 'Заголовок, показываемый вместе с виджетом.' },
  { name: 'order', type: 'number', default: '0', description: 'Позиция среди виджетов слота, меньшие значения идут первыми.' },
  { name: 'permission', type: 'string', default: '', description: 'Только для клиентских слотов: имя клиентского разрешения или Any.' },
  { name: 'productIds', type: 'number[]', default: '[]', description: 'Продукты, к которым привязан виджет; он показывается только там, где услуга слота относится к одному из них. Пустой список показывает его для каждого продукта. Администратор может изменить привязку на собственной странице плагина, на вкладке «Настройки».' },
  { name: 'contextKeys', type: 'string[]', default: '[]', description: 'Контекст, который виджету нужен от слота. Хост проверяет ключи для вызывающего и передаёт плагину только их.' }
]" />

### Обратные вызовы извне {#callbacks-from-outside}

Платёжный шлюз обращается к серверу панели от сервера к серверу, без вошедшего пользователя: вебхук карты, предварительная проверка и подтверждение, URL результата банка. Плагин, реализующий `IPluginEndpoints`, может принимать их через публичную дверь без какого-либо кода шлюза в хосте. Это доступно плагину любого типа: платёжный плагин указывает `"capabilities": ["endpoints"]` в своём манифесте, а его класс реализует `IPluginEndpoints` наряду с `IPaymentPlugin`; плагину App возможность не нужна. Эта возможность открывает только эту дверь. Маршруты `api.client` и `api.admin`, страницы, меню и слоты плагина, не являющегося плагином App, не обслуживаются, что бы он ни объявлял. Манифест, где указан `endpoints`, а класс не реализует `IPluginEndpoints`, отклоняется при загрузке с `PLUGIN_ENDPOINTS_NOT_IMPLEMENTED`, а плагин, который её не указал, отвечает на свои обратные вызовы тем же `404 PLUGIN_ROUTE_NOT_FOUND`, что и неизвестный плагин.

Объявите каждый обратный вызов в `api.callbacks`, списке маршрутов с теми же правилами `method` и `path`, что и у `api.client` (`permission` не допускается, как и `streaming`; `rateLimit` игнорируется, потому что у двери собственный лимит):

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

Хост обслуживает их по адресу `/api/plugins/{id}/callback/...`, поэтому второй маршрут выше имеет вид `POST /api/plugins/{id}/callback/confirm/result`. Передайте этот адрес шлюзу.

Что делает хост:

- Он отвечает только на объявленный обратный вызов установленного и включённого плагина. Неизвестный плагин, выключенный или ненастроенный, необъявленный путь и неверный метод отвечают одинаково: `404 PLUGIN_ROUTE_NOT_FOUND`, поэтому дверь никогда не выдаёт, что установлено. Маршруты `api.client` и `api.admin` через неё недоступны.
- Здесь нет ни входа, ни заголовка CSRF. Плагин получает `call.Area == PluginArea.Callback`, ни ссылки на клиента, ни разрешений, фиксированную ссылку вызывающего `callback` и общее хранилище плагина.
- Тело передаётся байт в байт, никогда не разбирается и не сериализуется заново, поэтому подпись по нему по-прежнему проверяется. В `call.Headers` лежит список разрешённых заголовков запроса точно в том виде, как они получены (см. ниже), а в `call.Query` строка запроса.
- Обратный вызов может ответить через `PluginReply.Raw(status, body, contentType)` для шлюзов, ожидающих простой ответ вроде `OK` как `text/plain`: байты, статус и тип содержимого записываются как заданы, с `X-Content-Type-Options: nosniff`. «Сырой» ответ допускается только в обратном вызове (на клиентском или административном маршруте это ошибка плагина, `PLUGIN_FAILED`), его тип содержимого должен быть `text/plain`, `application/json`, `application/xml`, `application/x-www-form-urlencoded` или `text/html` (всё остальное, включая скрипты, даёт `PLUGIN_FAILED`), а его тело ограничено `PluginApi__MaxBodyBytes`. Каждый «сырой» ответ, не являющийся HTML, также несёт `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`.
- Обратный вызов может ответить через `PluginReply.Redirect(location, status)` (301, 302, 303, 307 или 308, по умолчанию 303), например чтобы отправить плательщика, вернувшегося со страницы шлюза, на страницу с результатом. Хост пишет статус и заголовок `Location` без тела; ответ не кэшируется и не передаёт реферер. Перенаправление принимается только в обратном вызове (на маршруте клиента или администратора это ошибка плагина, `PLUGIN_FAILED`). Хост проверяет адрес заново и строже, чем SDK: это либо путь на панели (один ведущий слэш, никогда `//`, без точечных сегментов, без закодированного слэша или обратного слэша, никогда под `/api`), либо абсолютный `https`-адрес без данных пользователя и без порта, на источнике клиентского портала или на источнике, который манифест называет в `externalOrigins`. В адресе нет перевода строки и других управляющих символов, пробелов, символов вне ASCII (кодируйте их процентами) и фрагмента (`#`), он не длиннее 2048 символов. Всё остальное это `PLUGIN_FAILED`, и `Location` не пишется. Не собирайте адрес из запроса, например из параметра: адрес вне разрешённых всё равно не пройдёт.
- Обратный вызов может ответить HTML-страницей через `PluginReply.Raw(200, bytes, "text/html; charset=utf-8")`, чтобы шлюз мог показать свою страницу оплаты (например, шаг в браузере). Страница отдаётся под строгой политикой, которую плагин изменить не может: ничто не загружается, не соединяется, не отправляет форму и не открывает фрейм, кроме точных `https`-источников из `externalOrigins` его манифеста (подстановочный знак и источник `http` не называют ничего), страницу нельзя встроить во фрейм, у неё нет базового адреса, и она работает в песочнице (скрипты и формы разрешены, но без источника панели, поэтому она не достаёт до сессии и хранилища панели). Она никогда не кэшируется и не отправляет реферер, потому что её адрес может нести платёжный токен. Встроенные скрипт и стиль выполняются; загружаемый скрипт должен идти из перечисленного источника.
- В `call.Headers` попадают только такие заголовки запроса: `Content-Type`, `Content-Length`, `User-Agent`, `Signature`, `Digest`, `Content-Digest`, `Date`, `Idempotency-Key`, `Webhook-Id`, `Webhook-Timestamp`, `Webhook-Signature` и любой заголовок `X-*`, кроме `X-Forwarded-*`, `X-Real-IP` и собственных заголовков хоста (`X-Language`, `X-Requested-With`, `X-Logout-Key`, `X-Service-Key`, `X-Renewed-Access-Token`). `Cookie`, `Authorization`, `Proxy-Authorization` и `Host` никогда не передаются. Если ваш шлюз подписывает заголовок, которого нет в этом списке, отправляйте его как заголовок `X-*` или помещайте в тело.
- Тело ограничено `PluginApi__MaxBodyBytes` (413 `PLUGIN_REQUEST_TOO_LARGE` сверх лимита), а каждый запрос к двери учитывается по адресу вызывающего относительно `RateLimit__PluginCallback` (429 сверх лимита).
- Сбой записывается в журнал только с идентификатором плагина, никогда с заголовком, запросом или телом.

Что должен сделать плагин: проверить вызов самостоятельно (подпись шлюза, контрольную сумму или общий секрет), прежде чем доверять чему-либо в нём, используя секрет из собственных настроек. Отвечайте `PluginReply.Problem(400, ...)` или `403` на вызов, который не проходит проверку, и ответом об успехе на тот, который проходит; делайте работу идемпотентной, потому что шлюзы доставляют одно и то же событие более одного раза. Ничто в хосте не гарантирует подлинность вызова.

Манифест, нарушающий одно из этих правил, отклоняется при установке и при запуске с кодом ошибки манифеста `PLUGIN_*`, называющим проблемный член (`PLUGIN_CALLBACK_INVALID` для обратного вызова, который объявляет разрешение или работает потоком, `PLUGIN_ROUTE_PATH_INVALID` и `PLUGIN_ROUTE_DUPLICATE` для его пути и повторов). Точные типы смотрите в `backend/src/Hostpanel.Sdk/Plugins/Manifest`.

### Просьба к хосту прочитать заказ {#order-read}

Платёжный плагин, чей обратный вызов узнал, что заказ, вероятно, изменился (вебхук или возврат плательщика), может попросить хост прочитать его сейчас, не дожидаясь собственного расписания хоста. Для этого нужен SDK 3.11.0 или новее, и это необязательно: проверяйте проверкой типа и обходитесь без неё, если хост её не поддерживает:

```csharp
if (call.Host is IPluginHostPaymentApi payment)
{
    await payment.RequestOrderReadAsync(gatewayOrderId, ct);
}
```

Запрос это подсказка, а не доказательство: плагин ничего не помечает оплаченным. Хост находит заказ по идентификатору вызывающего плагина, вызывает `GetStatusAsync` и проводит платёж только по этому ответу, тем же путём, что и возврат плательщика и сверка платежей, поэтому повтор безопасен, а неверная сумма отклоняется как раньше. Хост может проигнорировать запрос и никогда не сообщает плагину, прочитал ли он что-нибудь. Он игнорирует неизвестный заказ, заказ другого плагина, сессию, замещённую новой попыткой, идентификатор, который пуст, длиннее 255 символов или содержит управляющий символ, а также более `RateLimit__PluginOrderRead__PermitLimit` запросов (6) по одному заказу за `RateLimit__PluginOrderRead__WindowSeconds` (60) секунд. Плагин должен работать и без этого.

Чтение статуса никогда не двигает деньги. Если хост читает заказ счёта, уже проведённого через плагин, и шлюз теперь отвечает `Declined` (контракт использует это значение и для возврата, отмены и спорного платежа), он ничего не меняет в счёте и учёте платежей и один раз за платёжную сессию сообщает персоналу письмом, если только счёт сам не показывает возврат через этот шлюз.

Ответ `Reversed` — единственное исключение. Хост никогда не действует по одному лишь обратному вызову или вебхуку: он сам вызывает `GetStatusAsync` и отменяет платёж, только если ответ — `Reversed`, а счёт просто оплачен (нет возврата, кредит-ноты или возврата в процессе, это не пополнение баланса). Тогда он записывает отмену суммы, которую шлюз ещё держит как оплаченную по счёту, добавляет соответствующую запись в учёт, снова открывает счёт как неоплаченный, пишет персоналу и клиенту и закрывает платёжную сессию, поэтому повторный вызов, второе чтение или задача сверки не отменят тот же платёж дважды. Если счёт неоднозначен, `Reversed` обрабатывается как `Declined` выше: ничего не меняется, персонал уведомляется один раз.

Возврат, который запрашивает хост, несёт `RefundInstruction.TransactionId` (SDK 3.11.0 или новее): идентификатор транзакции, который сам плагин сообщил, когда платёж стал оплаченным, или `null`, если у хоста есть только идентификатор заказа.

### Возможности (capabilities) {#capabilities}

Манифест версии 2 может перечислять `capabilities`, каждая задана именем из `PluginCapabilities` SDK:

| Возможность | Допустима для | Требует | Класс плагина должен также реализовать |
|------------|------------|-------|--------------------------------------|
| `storedCredentials` | только `Payment` |  | `IStoredCredentialPlugin` |
| `paymentReturn` | только `Payment` |  | `IPaymentReturnPlugin` |
| `endpoints` | любой тип |  | `IPluginEndpoints` |
| `tax` | любой тип |  | `ITaxPlugin` |
| `fulfilment` | любой тип | | `IFulfilmentPlugin`; хост сообщает ему об оплаченных, возвращённых и просроченных цифровых счетах (SDK 3.24.0, хост 0.23.0). Плагину типа `Fulfilment` возможность не нужна |
| `provisioningPanel` | только `Provisioning` |  | `IProvisioningPanelPlugin` |
| `provisioningPanelLogin` | только `Provisioning` | `provisioningPanel` | `IProvisioningPanelLoginPlugin` |
| `provisioningPanelPackages` | только `Provisioning` | `provisioningPanel` | `IProvisioningPanelPackagesPlugin` |
| `provisioningPanelAccount` | только `Provisioning` | `provisioningPanel` | `IProvisioningPanelAccountPlugin` |
| `virtualServer` | только `Provisioning` |  | `IVirtualServerPlugin` |
| `virtualServerList` | только `Provisioning` |  | `IVirtualServerListPlugin` |
| `virtualServerSnapshots` | только `Provisioning` | `virtualServer` | `IVirtualServerSnapshotPlugin` |
| `virtualServerBackups` | только `Provisioning` | `virtualServer` | `IVirtualServerBackupPlugin` |
| `virtualServerFirewall` | только `Provisioning` | `virtualServer` | `IVirtualServerFirewallPlugin` |
| `virtualServerConsole` | только `Provisioning` | `virtualServer` | `IVirtualServerPlugin`, с поддержкой `CreateConsoleSessionAsync` |
| `virtualServerSshKeyRequired` | только `Provisioning` | `virtualServer` | `IVirtualServerPlugin`; хост запрашивает публичный SSH-ключ при заказе и всегда передаёт его в `CreateServerAsync`. Сервер без пароля root отвечает `SshKeyOnly` |
| `virtualServerPowerOff` | только `Provisioning` | `virtualServer` | `IVirtualServerPowerOffPlugin`; `StopServerAsync` становится мягким завершением работы, а `PowerOffServerAsync` — жёстким выключением питания |
| `virtualServerScheduledTerminate` | только `Provisioning` | `virtualServer` | `IVirtualServerScheduledTerminatePlugin`; хост вызывает `TerminateOrScheduleServerAsync` вместо `TerminateServerAsync` |
| `registrarOperations` | только `Registrar` |  | `IRegistrarOperationsPlugin` |
| `registrarEmailForwarding`, `registrarDnsManagement`, `registrarWhois`, `registrarChildNameservers`, `registrarDnssec`, `registrarRestore`, `registrarDomainList`, `registrarSuggestions`, `registrarBalance` | только `Registrar` |  | соответствующий интерфейс, например `IRegistrarWhoisPlugin` для `registrarWhois` |

Объявление возможности панели хостинга, виртуального сервера, регистратора или `tax` позволяет плагину загрузиться и показывает возможность на
странице плагинов. Хост вызывает контракты панели хостинга (см. [Плагины панели хостинга](#hosting-panel-plugins)) и регистратора
(см. «Плагины регистратора» ниже); контракты виртуального сервера и `tax` он пока не вызывает: функция начнёт использовать контракт,
когда будет выпущена, а плагин, объявивший его раньше, загружается, но к нему не обращаются.

Плагин регистратора, чьему реестру нужно больше, чем стандартный контакт, объявляет это в блоке `domainFields` манифеста (версия манифеста 2): каждый набор называет `zones`, к которым он относится, вид владельца `holder` (`any`, `individual` или `organization`), `operations` (`register`, `transfer`, `contactChange`) и `fields`, которые нужно спросить, у каждого есть ключ, подпись, тип (`text`, `textarea`, `select`, `date`, `number`, `url`), признак обязательности и необязательные длина, шаблон и варианты. Хост рисует поля при оформлении заказа, в заказе на перенос и в формах контакта, проверяет значения правилами SDK `PluginDomainFieldRules` до оформления заказа и до вызова регистратора, хранит их зашифрованными и передаёт плагину без изменений как `ExtendedAttributes` контекстов регистрации, переноса и смены контакта. Хост ничего не знает ни об одной зоне: что спрашивать и для каких зон, берётся только из вашего манифеста.

Плагин `App` отвечает на маршруты и показывает страницы, меню и слоты без каких-либо объявлений. Любой другой тип, объявляющий
маршруты `api` или меню, страницы или слоты `ui`, должен объявить `endpoints`, иначе пакет отклоняется при установке и пропускается
при запуске (`PLUGIN_ENDPOINTS_NOT_DECLARED`). Так один плагин, например плагин `Fulfilment`, который продаёт кредиты,
может дать клиенту ещё и свой экран. Неизвестное имя, имя, объявленное дважды, возможность для типа, которому её нельзя
(`storedCredentials` не для `Payment`, `virtualServer` для `Registrar`) или возможность без той, которую она
требует (`virtualServerSnapshots` без `virtualServer`), отклоняются так же (`PLUGIN_CAPABILITY_NOT_ALLOWED`).

Манифест, объявляющий `serverSettings` без `provisioningPanel` или `virtualServer`, отклоняется с `PLUGIN_MANIFEST_SERVER_SETTINGS_NOT_ALLOWED`, а неверный или повторяющийся ключ настройки сервера либо настройка с `connectionRole` — с `PLUGIN_MANIFEST_SERVER_SETTING_KEY_INVALID`.

Объявленная возможность сверяется с классом при активации плагина. Если класс не реализует
интерфейс, обещанный возможностью, плагин не активируется ни для чего, включая вызовы собственного типа: платёжный
плагин, объявивший `storedCredentials` без реализации `IStoredCredentialPlugin`, не принимает платежи, а
плагин исполнения (fulfilment), объявивший `endpoints` без реализации `IPluginEndpoints`, не получает вызовов исполнения. В
журнале администратора названы плагин и возможность.

### Плагины регистратора {#registrar-plugins}

Регистратор это плагин, чей id указывает TLD или домен: администратор выбирает его из установленных плагинов регистратора, а хост
хранит id. Сохранённое значение сопоставляется с id плагина без учёта регистра. Хост вызывает плагин регистратора, только если он
объявляет `registrarOperations`, и собирает передаваемое подключение из сохранённых настроек плагина по их `connectionRole`
(см. ниже), поэтому хост не знает ни одного ключа ваших настроек. Плагин, который не включён, не имеет обязательной настройки или
находится посреди миграции данных, считается ненастроенным, и его домены отвечают `REGISTRAR_NOT_CONFIGURED`.

Что включает каждая возможность в интерфейсах:

| Возможность | Что делает хост |
|---|---|
| `registrarOperations` | проверка доступности, регистрация, перенос, продление, проверка активности, серверы имён, контакт, блокировка, приватность, автопродление, EPP-код, исходящий перенос, DNS-записи, цены TLD и Test Connection |
| `registrarDnsManagement` | переключатель управления DNS и раздел DNS-записей домена |
| `registrarEmailForwarding` | переключатель пересылки почты и её правила |
| `registrarWhois` | WHOIS-запрос |

Остальные возможности регистратора (баланс, дочерние серверы имён, DNSSEC, восстановление, список доменов, подсказки) принимаются и
показываются, но хост их пока не вызывает. Действие, возможность которого плагин не объявил, скрыто в панели администратора и в
портале, а если его всё же запросить, отвечает `REGISTRAR_OPERATION_UNSUPPORTED`.

Причина отказа превращается в один код и одно предложение на языке пользователя, а ваш собственный текст не показывается никогда:

| Причина | Код |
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

Заказ, который плагин принял, но не завершил, возвращается с `Pending` или `RequiresPolling`, и хост спрашивает снова через
`CheckDomainActiveAsync`. Продление несёт `CurrentExpiresAt`, срок, который хранил хост, поэтому уже выполненное продление
получает ответ `AlreadyApplied`, а не списывает деньги второй раз. Исключение означает, что результат неизвестен, и никогда не
читается как отказ. Имя с премиальной ценой считается недоступным, потому что хост продаёт по цене TLD.

### Серверные модули {#server-modules}

Плагин `Provisioning`, объявляющий `provisioningPanel`, `virtualServer` или `virtualServerList`, перечисляет обслуживаемые им
серверные модули в `serverModules`, например `"serverModules": ["example-panel"]`: это короткие имена, которые администратор выбирает
как тип панели управления сервера, и хост отправляет плагину серверы этих модулей. Каждый идентификатор состоит из 1-50 ASCII-букв,
цифр, дефисов, точек или подчёркиваний, идентификаторы не повторяются (регистр не учитывается), а список содержит хотя бы один.
Плагин, не объявляющий ни одной из этих возможностей, модулей не перечисляет. Список, нарушающий это, отклоняется при установке и при
запуске с `PLUGIN_MANIFEST_SERVER_MODULES_INVALID`.

### Плагины панели хостинга {#hosting-panel-plugins}

Плагин `Provisioning`, объявивший `provisioningPanel` и реализующий `IProvisioningPanelPlugin`, вызывается для каждого сервера,
модуль которого он обслуживает. Хост обращается к нему тем же кодом, что управляет собственными панелями, поэтому заказ, услуга и
экраны серверов ведут себя одинаково, кто бы ни управлял панелью.

| Операция | Когда хост её вызывает |
| --- | --- |
| `CreateAccountAsync` | заказ или настройка услуги проходят провижининг |
| `SuspendAccountAsync`, `UnsuspendAccountAsync` | услугу приостанавливают и снова включают |
| `TerminateAccountAsync` | услугу удаляют |
| `ChangePackageAsync`, `ChangePasswordAsync` | клиент или сотрудник меняет пакет или пароль |
| `CreateSsoLinkAsync` | ссылка для входа в панель управления за кнопкой **Открыть панель**. Хост проверяет ссылку сам, поэтому плагину не нужно повторять проверку: она открывается только как адрес `https` без имени пользователя на собственном имени хоста сервера или на хосте, по которому вызывается его API, иначе `SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED`. Панель без такой ссылки отвечает `NotSupported`; тогда кнопка переходит к `GetLoginDetailsAsync`, если объявлено `provisioningPanelLogin` |
| `ListAccountsAsync`, `GetUsageAsync` | отчёт об использовании диска: аккаунты постранично, затем использование каждого |
| `TestConnectionAsync` | «Проверить соединение» на сервере и периодическая синхронизация числа аккаунтов |
| `GetLoginDetailsAsync` | данные для входа в аккаунт, только если объявлено `provisioningPanelLogin`; без него хост отвечает, что действие не поддерживается. **Открыть панель** показывает их (страница входа, имя пользователя, домен, адрес сервера, никогда не пароль), когда `CreateSsoLinkAsync` отвечает `NotSupported`. Страница входа должна быть абсолютным адресом `http` или `https` без имени пользователя, иначе хост отвечает `SERVICE_CREDENTIALS_UPSTREAM_FAILED` |
| `GetAccountAsync` | синхронизация услуги с панелью и чтение после создания аккаунта: один аккаунт по его ссылке, только если объявлено `provisioningPanelAccount`; без него хост отвечает, что действие не поддерживается |
| `ListPackagesAsync` | диалог **Сменить тариф** услуги, только если объявлено `provisioningPanelPackages`: названия тарифов, которые предлагает панель, показываются списком для выбора. Если у плагина нет этой возможности, хост отвечает `PANEL_OPERATION_NOT_SUPPORTED`, и в диалоге остаётся поле, куда название вводится вручную |

**Чтение одного аккаунта.** Плагин, который также реализует `IProvisioningPanelAccountPlugin` и объявляет `provisioningPanelAccount`, позволяет хосту прочитать один аккаунт по его `ProvisioningRef`: статус, домен, пакет и, если панель его сообщает, `IpAddress` (адрес IPv4 или IPv6 в текстовом виде, всё остальное игнорируется). Поле, которое панель оставила `null`, показывается как не сообщённое. Хост читает аккаунт сразу после создания, чтобы записать IP-адрес в услугу, и когда сотрудник нажимает **Синхронизировать с панелью** в услуге. Чтение ничего не меняет в панели. Синхронизация считает источником истины платформу: через перечисленные выше операции она просит панель приостановить или возобновить аккаунт в соответствии с услугой и сменить пакет на пакет продукта, устанавливает сохранённый пароль только если сотрудник отметил флажок и записывает IP-адрес, который сообщила панель. Домен только показывается и никогда не меняется. Без этой возможности синхронизация отвечает `PANEL_OPERATION_NOT_SUPPORTED`, а после создания аккаунта неудачное чтение только записывается в журнал, и выдача услуги проходит.

**Какой плагин обслуживает сервер.** Идентификатор модуля сервера сравнивается с `serverModules` каждого плагина без учёта регистра,
поэтому сервер, сохранённый как `DirectAdmin`, обслуживает плагин, объявивший `directadmin`. Ничего сохранённого не переписывается: услуга
сохраняет сервер и `ProvisioningRef`, а учётные данные, которые уже хранит сервер, попадают в плагин через `PanelServerConnection`.
Один модуль обслуживает один плагин: если его объявили два установленных плагина, каждый вызов отклоняется с `PANEL_PLUGIN_CONFLICT`.
Плагин, который установлен, но выключен, не настроен, ждёт миграции данных или не реализует объявленную возможность, отвечает
`PANEL_PLUGIN_UNAVAILABLE`, и хост никогда не переключается на другой провайдер. Установите и включите плагин до обновления
развёртывания, серверами которого управляла панель, ставшая плагином.

**Что делает ответ.** Каждая операция отвечает `PanelOperationOutcome`:

| Результат | В хосте |
| --- | --- |
| `Succeeded`, `AlreadyApplied` | Операция выполнена. Повтор выполненной операции считается успехом, поэтому повторить безопасно. |
| `Pending` | Панель приняла работу и завершит её сама. Для всех операций, кроме создания, хост считает её выполненной и пишет в журнал. При создании услуга остаётся в ожидании, а вызывающему сообщают `PROVISIONING_PENDING`, чтобы он повторил; когда аккаунт будет готов, отвечайте `AlreadyApplied` для этого имени пользователя, и следующая попытка его примет. |
| `NotFound` | В панели нет такого аккаунта: `PANEL_ACCOUNT_NOT_FOUND`. Удаление уже отсутствующего аккаунта считается выполненным. |
| `NotSupported` | `PANEL_OPERATION_NOT_SUPPORTED`. |
| `Refused` | Код `PanelRefusalReason`: `PackageUnknown` даёт `PANEL_PACKAGE_UNKNOWN`, `UsernameInvalid` даёт `PANEL_USERNAME_INVALID`, `DomainInvalid` даёт `PANEL_DOMAIN_INVALID`, `PasswordRejected` даёт `PANEL_PASSWORD_REJECTED`, `LimitReached` даёт `PANEL_LIMIT_REACHED`, `AccessDenied` даёт `PANEL_ACCESS_DENIED`, любая другая причина даёт `PANEL_REFUSED`. Читатель видит фразу этого кода на своём языке, а не текст плагина. |

Исключение плагина записывается в журнал только с идентификатором плагина, операцией и типом исключения, без сообщения, а ответом
становится общая ошибка внешней системы. Создание, завершившееся исключением, оставляет результат неизвестным
(`PROVISIONING_OUTCOME_UNKNOWN`), и повтор примет аккаунт, если он есть, поэтому создание должно быть идемпотентным по имени
пользователя и отвечать `AlreadyApplied` для уже существующего аккаунта; это проверяет `ProvisioningContract.AssertCreateIsIdempotentAsync`.

**Подключение.** Плагин получает сервер так, как его хранит хост: имя хоста, адрес, `UseSsl`, имя пользователя, хеш доступа, API-токен и
`Password`, а `Port` равен null, потому что хост не хранит порт панели. Секреты печатаются как `***` в строке журнала и в исключении, и
плагин не пишет их в журнал. Сохранённый пароль читается только для вызова плагина; ни один провайдер, встроенный в хост, его не получает.

### Плагины виртуальных серверов {#virtual-server-plugins}

Плагин `Provisioning`, который объявляет `virtualServer` и реализует `IVirtualServerPlugin`, вызывается для каждого сервера его
модуля через тот же код провижининга, что и панель хостинга: виртуальный сервер — это услуга на известном хосту сервере. Какой вид
плагина обслуживает услугу, решается в одном месте — по возможности плагина, который обслуживает модуль сервера, а не по названию
модуля. Модуль, который обслуживает и плагин панели хостинга, остаётся за плагином панели.

| Операция | Когда хост её вызывает |
| --- | --- |
| `CreateServerAsync` | провижининг заказа. Домен услуги — имя и имя хоста сервера (оно сохраняется до первого вызова, поэтому повтор отправляет то же имя, а плагин отвечает `AlreadyApplied` с той же ссылкой), название пакета продукта — тариф, пароль услуги — пароль root. Образ у продукта пока не задаётся, поэтому идентификатор образа пуст. |
| `SuspendServerAsync`, `UnsuspendServerAsync` | сотрудник или цикл биллинга приостанавливает или возобновляет услугу. |
| `TerminateServerAsync` | услуга завершается. Сервер, которого на платформе уже нет, считается удалённым. |
| `TerminateOrScheduleServerAsync` (`IVirtualServerScheduledTerminatePlugin`, объявляется как `virtualServerScheduledTerminate`) | услуга завершается — вместо `TerminateServerAsync` для платформы, которая удаляет сервер только позже (например, в конце оплаченного срока). Плагин отвечает `VirtualServerTermination.RemovalScheduledAt`, хост завершает услугу, сохраняет дату и больше не отправляет завершение; повторный вызов отвечает `AlreadyApplied` с той же датой. |
| `ChangePlanAsync` | **Change package** на услуге. |
| `TestServerConnectionAsync` | **Test connection** на сервере в панели администратора. |
| `StartServerAsync`, `StopServerAsync`, `RebootServerAsync` | клиент нажимает **Запустить**, **Остановить** или **Перезагрузить** в карточке **Управление сервером** активной услуги. |
| `PowerOffServerAsync` (`IVirtualServerPowerOffPlugin`, объявляется как `virtualServerPowerOff`) | сотрудник нажимает **Принудительно выключить**, или клиент, если продукт это разрешает (`allowClientForcePowerOff`). Кнопка показывается только если плагин объявляет эту возможность. Идемпотентен, как остановка. |
| `RebuildServerAsync` | клиент пересобирает сервер. Хост сначала читает `ListImagesAsync` и отказывает в идентификаторе образа, которого нет в списке (`PANEL_IMAGE_UNKNOWN`), до вызова плагина. Он отправляет пароль root, который сгенерировал сам. Он также передаёт публичный SSH-ключ услуги в `SshPublicKey`, потому что пересборка стирает ключи прежней установки; для плагина, объявляющего `virtualServerSshKeyRequired`, он никогда не `null`, а услуге без ключа отказывается с `PRODUCT_SSH_KEY_REQUIRED` до вызова плагина. |
| `ResetRootPasswordAsync` | клиент просит новый пароль root; хост отправляет пароль, который сгенерировал сам. |
| `CreateConsoleSessionAsync` | клиент открывает консоль. Вызывается только если плагин объявляет `virtualServerConsole`. Консоль — это адрес (`Url`) или, в структурированной форме, конечная точка (`VirtualServerConsole.FromEndpoint`: `Protocol` `Vnc`, `Serial` или `Web`, `Host`, `Port` и секретный `Password`), которую клиент открывает своим клиентом; хост проверяет её, отдаёт один раз и никогда не пишет пароль в журнал. Плагин, отвечающий в этой форме, задаёт `minHostVersion` первым выпуском хоста, который её показывает. |
| `GetServerUsageAsync` | карточка читает состояние и нагрузку сервера. |
| `ListImagesAsync` | карточка перечисляет образы, доступные для пересборки, а форма продукта перечисляет образы, из которых сервер можно создать и пересобрать. |
| `ListPlansAsync` | форма продукта перечисляет тарифы, по которым можно задать размер продукта; выбранный тариф сохраняется как пакет продукта и отправляется как план при создании. У тарифа может быть `DisplayName`, когда имена тарифов платформы не уникальны и `Name` содержит идентификатор тарифа: форма показывает `DisplayName ?? Name`, а хост по-прежнему сохраняет и отправляет `Name`. |
| `ListServersAsync` (`IVirtualServerListPlugin`, объявляется как `virtualServerList`) | **Серверы платформы** в списке серверов постранично читают серверы платформы по курсору, чтобы сравнить их с услугами хоста. Плагин, который его не объявил, отвечает `PANEL_OPERATION_NOT_SUPPORTED`. |

Ответы те же, что у панели хостинга: `Succeeded`, `AlreadyApplied` и `Pending` — выполнено, `NotFound` — `PANEL_ACCOUNT_NOT_FOUND`,
`NotSupported` — `PANEL_OPERATION_NOT_SUPPORTED`, отказ отвечает кодом своего `PanelRefusalReason`. Плагин, который не может задать
присланный пароль root и создаёт свой, возвращает его в `VirtualServerInstance.GeneratedPassword`, и хост сохраняет его в услуге.
Плагин, который бросает исключение, записывается в журнал только по идентификатору плагина, операции и типу исключения, а создание,
которое бросило исключение, оставляет услугу в ожидании с `PROVISIONING_OUTCOME_UNKNOWN`, и повтор находит сервер по имени. Пароль root, который сгенерировала платформа (`VirtualServerRootPassword.GeneratedPassword`), показывается клиенту, а если его нет, то
тот, что отправил хост. Хост отвечает им один раз с `Cache-Control: no-store` и никогда не хранит, не пишет в журнал и не заносит в аудит.
Адрес консоли тоже учётные данные: хост передаёт его дальше, только если это абсолютный адрес `https` без user info, а `ExpiresAt`
задан, находится в будущем и не дальше чем через час (платформа, которая не сообщает срок действия адреса, получает отказ с
`SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED`), и в журнал адрес не попадает. Адрес может быть на любом хосте, потому что платформы отдают консоли
со своих хостов, поэтому держите срок жизни коротким. Показатель использования, который отрицателен или не число, отбрасывается, а загрузка
процессора выше 100 показывается как 100. Список тарифов и список серверов читает администратор: список просматривается до последней страницы (не более 1000 страниц), и по нему ничего не меняется.

**Только SSH-ключ.** Платформа, которая не даёт root пароль, отвечает при создании `VirtualServerInstance.SshKeyOnly` без `GeneratedPassword` и `PasswordUnknown`. Хост помечает услугу как доступную только по SSH-ключу, не хранит пароль, показывает «Доступ только по SSH-ключу» и не предлагает сброс пароля root (`SERVICE_SSH_KEY_ONLY`). Плагин, чья платформа не может создать сервер без ключа, объявляет `virtualServerSshKeyRequired`: заказ, пробный период и создание сотрудником запрашивают публичный ключ ED25519, отказывают в отсутствующем или неверном (`PRODUCT_SSH_KEY_REQUIRED`, `PRODUCT_SSH_KEY_INVALID`) и всегда передают его в `VirtualServerCreateContext.SshPublicKey`; плагин отказывает в создании без ключа с `PanelRefusalReason.Other`. Ответ проверяет `VirtualServerContract.AssertSshKeyOnlyIsReportedAsync`.

### Профиль SSH-агента плагина панели хостинга {#ssh-agent-profile}

Для сервера плагина панели SSH-ключами можно управлять через SSH-агент, который ведёт хост (см. [SSH-агент ключей](../servers/ssh-key-agent.md)). Агенту нужен профиль, который говорит, как распознавать аккаунты панели; плагин поставляет свой, поэтому хост не называет ни одну панель. Плагин, объявляющий `provisioningPanel`, указывает в манифесте `sshAgentProfile` и кладёт файлы в свой пакет:

| Путь в пакете | Что содержит |
| --- | --- |
| `agent/profile.conf` | Профиль: один файл в собственном формате конфигурации агента (один раздел `[agent]`). Не больше 8 КиБ. `provider` должен совпадать с `sshAgentProfile`, а `binding` должен быть пустым, потому что хост задаёт его для каждого сервера. Можно задавать только ключи, которые знает агент, а `helper_dir` и `account_check_command` должны оставаться внутри `/usr/local/libexec/hostpanel-ssh-key-agent`. |
| `agent/helpers/<name>` | Небольшие программы, которые агент запускает для профиля, по одному файлу прямо в папке, устанавливаются в папку помощников профиля. Не больше 32 файлов по 64 КиБ. Имя: буква или цифра, затем буквы, цифры, точки, подчёркивания или дефисы. |

Файлы покрываются подписью пакета, как и всё остальное, а хост проверяет их пакетом `Hostpanel.Sdk.Packaging`, тем же кодом, который вы запускаете до публикации (`PluginAgentPackageChecker`). Профиль, нарушающий правило, отклоняется при установке (`PLUGIN_MANIFEST_SSH_AGENT_PROFILE_INVALID`, `PLUGIN_MANIFEST_SSH_AGENT_PROFILE_NOT_ALLOWED`, `PLUGIN_SSH_AGENT_PROFILE_MISSING`, `PLUGIN_SSH_AGENT_PROFILE_FILE_INVALID` и `PLUGIN_SSH_AGENT_HELPER_INVALID`). Плагин, установленный до появления правила, остаётся загруженным, а у его серверов просто нет профиля для установки, с одним предупреждением в журнале.

Для сервера, модуль которого обслуживает плагин, хост предлагает профиль в SSH-диалоге сервера и собирает для него установочный комплект: агент и его файлы плюс профиль и помощники плагина, упакованные каждый раз одинаково, так что SHA256, который видит администратор, совпадает с SHA256 загруженного файла (`GET /api/public/ssh-agent/bundle.tar.gz?profile=<id>`; для идентификатора, который не поставляет ни один загруженный плагин, ответ 404 `SSH_AGENT_PROFILE_NOT_FOUND`). Файл плагина заменяет встроенный файл хоста по тому же пути. Два плагина с одним идентификатором профиля не допускаются: второй загружается без своего профиля.

### Роли подключения регистратора {#registrar-connection-roles}

Плагин `Registrar` может указать, какой член подключения регистратора заполняет настройка, через `connectionRole` этой настройки:
`accountName`, `apiKey` (настройка `secret`), `apiUrl` (настройка `url`), `clientIp` или `testMode` (настройка `boolean`). Роль
даётся только одной настройке, а плагин, который задаёт любую роль, задаёт обе: `accountName` и `apiKey`. Манифест, нарушающий это,
отклоняется с `PLUGIN_MANIFEST_CONNECTION_ROLE_NOT_REGISTRAR`, `PLUGIN_MANIFEST_CONNECTION_ROLE_DUPLICATE`,
`PLUGIN_MANIFEST_CONNECTION_ROLE_TYPE_MISMATCH` или `PLUGIN_MANIFEST_CONNECTION_ROLES_INCOMPLETE`. Это проверки
пакета упаковки, поэтому запуск пакета на вашем плагине до публикации находит их первым.

### Транспорт панели {#the-panel-transport}

Плагин панели хостинга, виртуального сервера или регистратора принимает `IPanelTransport` в конструкторе и строит каждый запрос на
выданном им клиенте, а собственный `HttpClient` не создаёт. Клиент хоста отказывает адресам loopback, link-local и метаданных
облака, не следует перенаправлениям (ответ 3xx доходит до плагина как есть), никогда не повторяет запрос и сдаётся через 120
секунд. `CreateClient(server)` нужно запрашивать, когда плагин общается с сервером, для которого у него есть `PanelServerConnection`: если
оператор отметил «Доверять самоподписанному сертификату этого сервера» в форме сервера, такой клиент принимает сертификат
имени хоста этого сервера и больше ничей. Эта настройка принадлежит только оператору и по умолчанию выключена; у плагина нет
собственного переключателя. Хост не хранит порт панели, поэтому `PanelServerConnection.Port` равен `null`, и плагин использует свой порт по умолчанию.
`PanelServerConnection` также несёт `UseSsl` и `Password` в том виде, в каком их хранит сервер. Плагин владеет выданным ему `HttpClient` и освобождает его по окончании работы (`using var http = transport.CreateClient(server);`).

Каждая запись в `fields`:

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Ключ настройки, читаемый через GetConfig(key).' },
  { name: 'label', type: 'string', default: '', description: 'Подпись рядом с полем на странице интеграции.' },
  { name: 'type', type: 'string', default: 'text', description: 'Тип поля: text, secret, select или textarea.' },
  { name: 'required', type: 'boolean', default: 'false', description: 'Если true, страница интеграции показывает «Не настроено», пока это поле не заполнено.' }
]" />

## Сайты и базы данных на хостинге клиента {#hosting-access}

Плагин, который что-то выкладывает на хостинг клиента (конструктор сайтов, магазин, инструмент деплоя), может попросить хост
создать нужные ему сайт и базу данных, а не просить клиента сделать это вручную. Нужен SDK 3.9.0 или новее. Объявите нужное в
манифесте и читайте это во время работы через `IPluginHostHostingApi`, который расширяет `IPluginHostApi`, не меняя его:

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

| Метод | Требует | Что делает |
|-------|---------|------------|
| `GetHostingCapabilitiesAsync` | любой из `ssh`, `websites`, `databases` | Сообщает, что из трёх поддерживает услуга, и версии PHP её сервера. Вид, не объявленный в манифесте, читается как false. |
| `EnsureWebsiteAsync` | `websites` | Гарантирует, что сайт существует как описано. Повтор с той же спецификацией отвечает сохранённым сайтом без обращения к серверу; с другой обновляются и сервер, и запись. В ответе `PhpCliPath` (SDK 3.16.0) это абсолютный путь к консольному бинарнику PHP версии сайта, чтобы деплой запускал тот же PHP, что и сайт; он равен null, если у сайта нет PHP или сервер не сообщил путь. Сайт, сохранённый до того, как хост начал хранить путь, при следующем вызове создаётся ещё раз, чтобы узнать его. |
| `RemoveWebsiteAsync` | `websites` | Удаляет сайт, созданный этим плагином. Повторное удаление допустимо. |
| `EnsureDatabaseAsync` | `databases` | Гарантирует, что база для метки существует. Пароль есть в ответе на вызов, создавший базу, и больше нигде: повтор отвечает той же базой с пустым паролем. |
| `RemoveDatabaseAsync` | `databases` | Удаляет базу, созданную этим плагином. Повторное удаление допустимо. |

Правила хоста, в этом порядке; отказ на любом шаге это `PluginHostAccessException`, в `Failure` которого указана причина:

1. Вызов относится к клиентской части, у вызывающего есть право управлять доступом к аккаунту (то же, которое клиентский портал требует для SSH-ключей), а манифест объявляет этот вид. Иначе `NotAllowed`.
2. Услуга принадлежит клиенту вызова. Несуществующая услуга и чужая дают одинаковый `NotFound`.
3. Администратор привязал продукт услуги к одному из ваших виджетов. Иначе `NotAllowed`. Для удаления привязка не нужна.
4. Запрос допустим: имя хоста это домен самой услуги или его поддомен, в нижнем регистре; корень документов это относительный путь из одного-шести простых сегментов внутри домашней папки аккаунта (без точки в начале, не длиннее 200 символов); версия PHP записана как `8.3`; `DocumentRootMayBeLink` требует версию PHP; метка базы это строчная буква и до четырнадцати строчных букв или цифр. Иначе `InvalidRequest`.
5. У услуги есть хостинг-аккаунт на сервере, который умеет создавать сайты. Иначе `Unavailable`.
6. Имя хоста или метка не принадлежат другому плагину (`Conflict`), а у услуги меньше 25 сайтов и 25 баз (`LimitReached`).
7. Бюджет плагина на изменения хостинга для клиента не исчерпан (`RateLimit:HostingResources`, по умолчанию 10 в минуту). Исчерпанный бюджет даёт `ServerUnavailable`; хост не продолжает, если не может посчитать.
8. Плагин всё ещё включён. Если плагин выключили во время вызова, он получает `NotAllowed`, а только что созданное убирается.

Сайт или база всегда создаются на собственном сервере и аккаунте услуги: ничто из присланного плагином не может назвать другой.
Созданное плагином принадлежит этому плагину: другой плагин не может удалить его через этот API. Когда услугу прекращают, хост
помечает её сайты и базы удалёнными без обращения к серверу, потому что хостинг-аккаунта больше нет. Пользователь базы может
подключаться только с самого сервера (`127.0.0.1`, порт `3306`), поэтому плагин, который выкладывает по SSH, использует её из
деплоя. Храните пароль там, где храните собственные секреты, и не пишите его в журнал: хост печатает его как `***`, копии не
хранит, а потерянный пароль означает удалить базу и создать её снова.

## Подключение к серверу услуги клиента {#service-connection}

Плагину, который работает с панелью за услугой клиента (вкладка резервных копий, страница использования, быстрое действие на странице услуги),
нужно знать, на каком сервере работает услуга и какой аккаунт для неё хранит панель. Для этого нужен SDK 3.11.0 или новее.
Объявите доступ в манифесте и читайте его во время работы через `IPluginHostServiceConnectionApi`, который расширяет
`IPluginHostApi`, не меняя его:

```json
"hostAccess": ["serviceConnection"]
```

```csharp
if (host is IPluginHostServiceConnectionApi connections)
{
    PanelAccountContext account = await connections.ResolveServiceConnectionAsync(serviceId, ct);
    // account.Server: сервер и сохранённые для него учётные данные, account.Service.ProvisioningRef: имя аккаунта.
}
```

Правила, которые применяет хост, в таком порядке. Отказ на любом шаге это `PluginHostAccessException`, в `Failure` которого указана причина:

1. Вызов идёт из клиентской области, вызывающий имеет право видеть пароли аккаунта (то же право, что требует клиентский портал), и манифест объявляет `serviceConnection`. Иначе `NotAllowed`. Вызов администратора не имеет клиента и ничего не получает.
2. Услуга принадлежит клиенту вызова. Несуществующая услуга и чужая дают один и тот же `NotFound`.
3. Администратор привязал продукт услуги к одному из ваших виджетов слота. Иначе `NotAllowed`. Поле `productIds` вашего манифеста никогда не учитывается.
4. Услуга активна, у неё есть ссылка провижининга, и она назначена на сервер, который ещё существует. Иначе `Unavailable`.
5. Плагин всё ещё включён. Иначе `NotAllowed`.

Каждая выдача записывается в журнал действий клиента как «Plugin {id} read the server connection of service #{n}», только с плагином и услугой,
и строка сохраняется до того, как ответ передан. Отказ строки не пишет.

Ответ содержит учётные данные, которые хост хранит для сервера (пароль, API-токен и ключ доступа, каждое только если сохранено).
Они предназначены только для вашей панели: отправляйте их только туда, не пишите в журнал, не возвращайте в ответе маршрута и не храните после вызова.
В любых сообщениях хоста они печатаются как `***`. Хост не хранит порт панели, поэтому `Port` равен `null`, и плагин использует свой порт по умолчанию, а `AccountId` равен `null`,
пока форма сервера его не сохраняет.

Вкладка услуги объявляется как любой другой виджет слота. Вкладка обращается к маршруту, а маршрут получает подключение по идентификатору услуги из своего пути:

```json
"ui": { "slots": [ { "slot": "client.service.tabs", "id": "backups", "title": "Backups", "contextKeys": ["serviceId"], "view": "views/backups.json" } ] },
"api": { "client": [ { "method": "get", "path": "/backups/{serviceId}", "permission": "ViewProductsServices" } ] }
```

## Продажа собственных продуктов {#sales}

Плагин может продавать разовые продукты, например пакеты кредитов, через оформление заказа и счета хоста. Нужны SDK 3.24.0 или новее, хост 0.23.0 или новее, вид `sales` в `hostAccess`, а чтобы узнавать об оплате предложения, возможность `fulfilment` (или тип `Fulfilment`) и `IFulfilmentPlugin`.

```json
"manifestVersion": 2,
"capabilities": ["endpoints", "fulfilment"],
"hostAccess": ["sales"],
"minHostVersion": "0.23.0"
```

```csharp
if (call.Host is not IPluginHostSalesApi sales)
{
    return; // хост старее
}

// Вызов из панели администратора: создать или обновить предложение.
var offer = await sales.SaveOfferAsync(
    new PluginOfferSpec("pack-500", "500 credits", null, 9.99m, Metadata: """{"credits":500}"""), ct);

// Вызов из клиентской панели: что может купить этот клиент, с CheckoutPath у каждого.
var offers = await sales.ListOffersAsync(ct);
```

- Сохранённое предложение — обычный продукт каталога цифрового типа с SKU `{pluginId}:{key}` в группе с названием плагина. Он покупается один раз: у услуги нет даты продления и повторяющейся суммы, на сервере ничего не создаётся, а страницы семейств продуктов витрины его не показывают. Отправьте клиента по `CheckoutPath` к обычному оформлению заказа.
- Хост хранит SKU в верхнем регистре. Сравнивайте `FulfilmentLine.Sku` без учёта регистра или сопоставляйте по `ProductId`. `BillingCycle` строки равен `null`, а её `Metadata` — то, что было сохранено на момент оформления заказа; последующее сохранение её не меняет.
- `PluginOffer.Metadata` возвращает сохранённые вами данные в текущем виде, в списках обеих панелей, поэтому собственная копия не нужна. Сравнивайте их как JSON, а не как текст. Не храните в них ничего секретного: каждый fulfilment-плагин, которому сообщают о счёте, видит metadata всех его строк.
- `Price` указывается в базовой валюте установки, больше нуля, с числом знаков не больше, чем у этой валюты. При сохранении цена пересчитывается в остальные включённые валюты, поэтому после изменения курсов сохраните предложение снова. Клиент видит цену в своей валюте оплаты.
- Записывать могут только вызовы из панели администратора. Вызов из клиентской панели возвращает только то, что клиент может купить, и только тому, кто вправе оформлять заказы.
- Плагину доступны только сохранённые им предложения. `Key` — строчные буквы и цифры, соединённые `-`, `_` или `.`, не более 32 символов; ключ вместе с id плагина должен уместиться в 64 символа SKU.
- `RemoveOfferAsync` снимает продукт с продажи и никогда не удаляет его, поэтому прошлые заказы и счета сохраняют его. Повторное сохранение того же ключа возвращает предложение.
- Пока плагину нельзя сообщить об оплате (он отключён, не настроен, ждёт миграции данных или удалён), его предложения не показываются в каталоге и их нельзя заказать (`PRODUCT_OFFER_UNAVAILABLE`, 409). Предложение, оплаченное до этого, доставляется после возвращения плагина. Купить предложение можно только через оформление заказа.
- Для предложения плагин должен принимать вызовы выполнения: без возможности `fulfilment` (или типа `Fulfilment`) `SaveOfferAsync` отклоняется с `NotAllowed`, а клиенту предложения не показываются.
- Пока плагин установлен, но его нельзя спросить, счёт с вашим предложением нельзя вернуть (`REFUND_ADVICE_UNAVAILABLE`); после удаления плагина можно. На такой счёт не выписывается кредит-нота на баланс (`CREDIT_NOTE_OFFER_REFUND_ONLY`). Если весь счёт возвращён до того, как вам сообщили об оплате, вам не сообщают ни об оплате, ни о возврате.
- В одном счёте рядом с вашим предложением могут быть другие строки, например домен или хостинг из той же корзины. `OnInvoiceRefundedAsync` вызывается снова при каждом следующем возврате по счёту: `RefundedAmount` — это всё, что возвращено на данный момент, а `InvoiceTotal` (SDK 3.24.0) — максимум, который можно вернуть, с налогом и остальными строками. `AccountCredit` — часть счёта, оплаченная кредитом с баланса клиента. `InvoiceTotal` её не включает, поэтому долю возврата считайте от их суммы. `RefundAdviceContext` содержит `InvoiceTotal`, `AccountCredit`, `AmountRefunded` и `TaxRate`.
- Услуга предложения — не хостинг. На её страницах нет использования ресурсов, пароля, SSH, смены тарифа и отмены, а виджет слота `client.service.tabs` или `admin.service.panels` показывается на ней только тогда, когда оператор или `productIds` вашего манифеста привязали виджет к этому продукту.
- Отказ — это `PluginHostAccessException`: `NotAllowed`, `InvalidRequest`, `Conflict` (SKU занят другим продуктом), `LimitReached` (100 предложений или лимит продуктов установки), `NotFound` или `Unavailable`.

## Названия продуктов {#product-names}

Плагин, который показывает продукты, например продукт каждой услуги из `ListServicesAsync` или продукты, на которые
настроена страница администратора, читает их названия через `IPluginHostCatalogApi`. Этот интерфейс расширяет
`IPluginHostApi`, не меняя его. Нужен SDK 3.18.0 или новее, вид `hostAccess` не нужен. Если хост старее и интерфейса нет,
покажите id:

```csharp
if (call.Host is IPluginHostCatalogApi catalog)
{
    IReadOnlyList<PluginProduct> products = await catalog.GetProductsAsync(productIds, ct);
    // products holds an id and a name for each product the caller may see, ordered by id.
}
```

Один вызов принимает не больше 50 разных id (`IPluginHostCatalogApi.MaxProductIds`); больше дает `ArgumentException`.
Повтор считается один раз, а id, который не положителен, не существует или не виден вызывающему, в ответ не попадает.
У продукта одно название, оно возвращается как сохранено.

Что можно прочитать, зависит от панели, из которой пришел вызов, и решает это хост:

- Вызов из панели администратора, с клиентом или без, читает любой продукт, в том числе скрытый и продукт в скрытой группе.
- Вызов из клиентской области читает только то, что этот пользователь видит в портале: продукт в каталоге (активный, в
  активной группе) или продукт одной из услуг клиента, если у пользователя есть право View Products & Services. Скрытый
  продукт не попадает в ответ, как будто его нет, поэтому клиентская страница о нем не узнает.

## Раскладка блоков {#layout-of-blocks}

Панель раскладывает блоки по их виду, в самом view ничего задавать не нужно. Подряд идущие блоки `stat` образуют одну сетку плиток, а `stat` с `format: "badge"` показывает значение бейджем. Подряд идущие блоки `link` образуют один переносимый ряд кнопок с рамкой; ссылка, которая ведёт за пределы панели, помечена значком внешней ссылки. Блок `header` на странице плагина является заголовком страницы, а внутри виджета на странице панели становится компактным заголовком раздела. Панель вкладок блока `tabs` прокручивается вбок, если вкладки не помещаются. На клиентской странице с макетом workspace заголовок с `compact` оставляет в строке основное действие, а два и более остальных убирает под одну кнопку «...»; `actions` блока `tabs` тоже стоят в таком меню. Давайте каждому действию подпись, понятную саму по себе.

Бейдж `stat`, который читает `source`, может окрашиваться по ответу через `toneWhen` (SDK 3.20.0, хост 0.12.0): список из 1–20 правил, каждое ровно `{ "field", "equals", "tone" }`. `field` — путь через точку в ответе собственного маршрута `source` блока (показываемое поле или любое другое), `equals` — одно значение или список значений, сравниваемых точно так же, как в `visibleWhen`, а `tone` — `neutral`, `info`, `success`, `warning`, `danger` или `primary`. Тон задаёт первое выполненное правило; если не выполнено ни одно, бейдж остаётся нейтральным. Правила читают тот же ответ, что и значение, поэтому лишнего запроса нет. `toneWhen` в любом другом месте или на `stat` без `source` или без формата `badge` отклоняется при установке с `PLUGIN_VIEW_CONDITION_INVALID`.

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

## Состояние представления {#view-state}

Представление страницы или слота (`{ "schema": 1, "blocks": [...] }`) может реагировать на собственные данные без перезагрузки. Это делают три необязательных
члена; всем нужен SDK 2.2.0 или новее, а схема представления остаётся 1.

**Условие** представляет собой одну форму, используемая в `visibleWhen` и в `followUp.until`, ровно с такими тремя членами:

```json
{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "site.status", "equals": ["ready", "live"] }
```

- `route` задаёт маршрут `GET`, объявленный в вашем манифесте в той же области, что и страница или слот.
- `field` задаёт путь через точки в JSON-ответе (буквы, цифры, `_` и `-` в каждом сегменте, не более 200 символов).
- `equals` задаёт одно значение JSON (строка, число, `true`, `false`, `null`) или список из 1-20 таких значений. Условие выполняется,
  когда поле строго равно одному из них: `"1"` не совпадает с `1`.

**`visibleWhen`** ставится на любой блок, включая действия заголовка и блоки внутри вкладок. Блок показывается, только когда
условие выполняется; пока оно читается, при сбое чтения или когда поля нет, блок остаётся скрытым. Оно читается снова,
когда обновляется собственный `id` блока. Скройте форму создания, когда сайт уже существует:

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

**Как часто читается маршрут.** Страница представляет собой один снимок ваших данных. Каждый блок, условие и карточка, называющие на странице один и тот же
маршрут `GET`, обслуживаются одним запросом, а панель отправляет новый только тогда, когда страница обновляется (этого потребовали
действие, форма, ход беседы или повторная проверка) после любого вызова, не являвшегося чтением, или когда
ход беседы начинается или заканчивается. Блок, появившийся позже, берёт ответ, который страница уже хранит, поэтому страница, называющая
один маршрут состояния в десяти местах, стоит одного запроса на обновление, а не десяти. Панель не хранит чтение дольше этого момента, ни одно
старше десяти секунд и ни одно с другой страницы. Маршрут, читаемый
несколькими блоками, всё равно читается один раз на каждое обновление, поэтому делайте ответ на него дешёвым.

**`confirm`** необязателен, это ключ текста, и допускается только внутри `submit` формы. Его текст является вопросом, который панель
задаёт перед отправкой формы, и в клиентском портале, и в админ-панели; без согласия читателя ничего не отправляется. Он работает как
`confirm` блока действия, а хост старше этого члена его игнорирует и отправляет форму сразу.

**`min`** и **`max`** это числа у поля `number`, оба необязательны. Кнопки шага не выходят за диапазон, а поле, у которого
`min` не отрицательный, не принимает знак минус. Это помощь читателю: значение по-прежнему проверяет ваш маршрут. Поле без
`placeholder` показывает подсказку для своего типа в клиентской части и свою подпись в админ-панели. Хост старше этих членов их игнорирует.

**`resetOnSuccess`** принимает `true` или `false` и допускается только внутри `submit` формы. После успешной отправки каждое поле
снова становится пустым.

**`followUp`** ставится на блок действия или внутрь `submit` формы, ровно с `refresh` и `until`. После
успешного вызова (и его обычного `refresh`) панель читает `until.route` снова и снова, каждый раз обновляя перечисленные блоки,
пока условие не выполнится (тогда ещё один раз), пока не кончатся попытки или пока читатель не покинет страницу. Неудавшееся
чтение считается попыткой. Наблюдение живёт дольше кнопки, которая его запустила, поэтому кнопка, скрывающая себя после завершения своей
работы (`visibleWhen` на тех же данных), его не останавливает. Предложение, которым ответило действие, убирается, когда
условие выполняется, поэтому строка вроде «публикуется» не переживает публикацию. Покажите результат публикации без
перезагрузки:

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

Оба примера предполагают, что в представлении есть также блоки с идентификаторами `site` и `publish-result`, а манифест объявляет
три маршрута в своём блоке `api` и ключи подписей в `locales.en`:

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

`refresh` перечисляет от 1 до 20 `id` блоков, каждый из которых есть в том же представлении. Давайте каждому блоку с `id` свой собственный, в любом
контейнере (вкладка, панель, заголовок): панель считает блоки с общим `id` одним блоком, поэтому обновление затронет все
их, а новая повторная проверка одного завершит выполняющуюся повторную проверку другого. Представление, в котором один `id` у двух блоков,
отклоняется при установке (`PLUGIN_VIEW_BLOCK_ID_REPEATED`); плагин, уже установленный с таким представлением, всё равно загружается,
хост пишет предупреждение в журнал, а панель рисует каждый блок, но действует на блоки с одним `id` как на один. `id` вкладки или источника предпросмотра является отдельным именем и может совпадать с `id`
блока. Как часто и как долго панель опрашивает, решает
хост, а не вы: каждые 3 секунды, не более 20 раз (около минуты). Долгая задача должна сообщать о своём состоянии
на маршруте `until`, а не ожидать больше времени.

**`repeatUntil`** ставится на блок действия или внутрь `submit` формы, ровно с `field` и `equals` (правила те же, что
в условии), и нужен для работы, которая длится дольше одного вызова. Хост обрывает вызов маршрута по истечении предела (по умолчанию 30 секунд для GET и 120 для изменений), поэтому долгая
задача делает за вызов один шаг и отвечает, как далеко продвинулась. Панель отправляет тот же вызов с тем же телом снова, пока
`field` ответа самого вызова не станет равен `equals`:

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

Кнопка всё это время занята, а `message` каждого ответа показывается как ход работы («Шаг 2 из 4»). `refresh`,
`followUp`, `resetOnSuccess` и `navigate` выполняются один раз, в конце. Отказ останавливает повторение и показывает своё
предложение, уход со страницы тоже его останавливает; кроме того, панель делает не более 20 вызовов с паузой в секунду между ними.
Поэтому ваш маршрут должен уметь продолжать: каждый вызов идёт дальше с шага, на котором закончил предыдущий, каким бы ни было тело, а
ещё одно нажатие завершает прерванную задачу. Хост старше этого члена (до 0.16.1) его игнорирует и делает один вызов на нажатие,
поэтому оставьте способ продолжить вручную. `followUp` только наблюдает за работой, которая идёт сама; `repeatUntil` её ведёт.

**`bodySource`** ставится на блок действия в клиентской области и заставляет кнопку отправлять то, что видел читатель. Он содержит
ровно `route` типа `GET` и от 1 до 10 `fields`, каждое из которых является членом тела (имя в camelCase, не член подписи вроде `title`)
и путь через точки, из которого он читается. Без него действие отправляет `{}`, как раньше.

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

Действию нужны `id` и маршрут `POST`, `PUT` или `PATCH`, а `labelSource` должен читать тот же маршрут: панель
делает одно чтение для обоих, поэтому кнопка отправляет значение, которое написано на ней. Кнопка отключена, пока каждый член не будет
прочитан как строка, число или булево значение. Тело фиксируется в момент нажатия. Отклонённый вызов заново читает данные и блоки
`refresh` действия, поэтому отвечайте на конфликт своим предложением; ваш маршрут, а не панель, решает, актуально ли ещё
значение. Действие карточки результата в событии чата несёт буквальное `body` той же формы; событие с
некорректным телом теряет это действие.

Действие может открыть в новой вкладке адрес, который вернул маршрут: `openUrlFrom` называет поле JSON-ответа с
абсолютным https URL (например, одноразовая ссылка входа). Панель открывает пустую вкладку по клику, чтобы браузер это
разрешил, читает поле после вызова и отправляет вкладку по адресу, только если он проходит ту же проверку, что и блок
ссылки (источник из `externalOrigins` страницы, шаблон `https://*.example.com` допускает все поддомены). Неудачный вызов
или отклонённый адрес закрывает вкладку и показывает обычную ошибку. `openUrlFrom` это имя из 1-64 букв, цифр или
подчёркиваний у действия с маршрутом и без `navigate`; иначе `PLUGIN_VIEW_OPEN_URL_INVALID`.

Представление, нарушающее эти правила, отклоняется при установке и пропускается при запуске: `PLUGIN_VIEW_ACTION_BODY_INVALID` (неверный
`bodySource` или `bodySource` не на своём месте), `PLUGIN_VIEW_CONDITION_INVALID` (неверное
условие, маршрут условия не `GET`, `visibleWhen` вне блока), `PLUGIN_VIEW_FOLLOW_UP_INVALID` (неверный
`followUp` или `repeatUntil` либо один из них не на своём месте, идентификатор в `refresh`, которого нет ни у одного блока, `resetOnSuccess` не булево или не внутри
`submit`) и `PLUGIN_VIEW_ROUTE_UNDECLARED` для маршрута условия, не объявленного в манифесте.

Две проверки были добавлены, когда плагины уже были установлены, поэтому они применяются только при **установке**: `PLUGIN_VIEW_BLOCK_ID_REPEATED`
(один `id` на нескольких блоках) и `PLUGIN_VIEW_INVALID` для члена отображения с неверным типом (`compact` заголовка,
`titleSource` или `subtitleSource`, `labelSource` действия, `note` предпросмотра, `display` таблицы). Плагин, который
уже установлен с таким представлением, не удаляется при обновлении хоста: он загружается, а хост пишет по одному предупреждению на каждую ошибку
в свой журнал. Исправьте их в следующей версии, потому что загрузка её будет отклонена, пока вы этого не сделаете.

## Рабочие экраны: компоновка, разделение и предпросмотр {#working-screens-layout-split-and-preview}

Требуется SDK 3.2.0 или новее; схема представления остаётся 1.

Клиентская страница может задать в `plugin.json` `"layout": "workspace"` (`PluginPageLayouts`): во всю ширину, без бокового меню услуги,
с узкой ссылкой назад к услуге (какая именно услуга, определяет параметр пути `{serviceId}`). Отсутствие значения означает `standard`. Страница администратора
не принимает компоновку. Неверное значение даёт `PLUGIN_PAGE_LAYOUT_UNKNOWN`.

`split` размещает две панели рядом, на телефоне друг под другом, и никогда не вкладывается в другой `split` (`PLUGIN_VIEW_SPLIT_INVALID`):

```json
{ "kind": "split", "panes": [ { "blocks": [ { "kind": "chat", "send": { "method": "post", "path": "/chat" } } ] },
                              { "blocks": [ { "kind": "preview", "sources": [ ] } ] } ] }
```

`preview` показывает один адрес в изолированном фрейме, только на клиентской странице:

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

До 5 `sources`, каждый ровно с `id`, `label`, маршрутом `GET` `route` и `field` с путём через точки; `size` равен `desktop` или `phone`, и
читатель может переключать оба. Неверная форма или предпросмотр в слоте либо на странице администратора даёт `PLUGIN_VIEW_PREVIEW_INVALID`.

Параметр запроса `hp-revision` зарезервирован за панелью: когда она рисует предпросмотр заново, она добавляет `hp-revision` к адресу, чтобы браузер не ответил страницей из кеша. Ваша страница не должна использовать это имя для своих нужд.

**Выбор элементов читателем.** Предпросмотр может объявить `selection`, а чат в том же документе `"selection": true`; оба выключены, когда не указаны:

```json
"selection": {
  "sources": ["preview"],
  "route": { "method": "post", "path": "/services/{serviceId}/site/selection" },
  "release": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "previewRelease" }
}
```

`sources` задаёт идентификаторы источников, в которых можно выбирать: рабочий сайт не включайте. Страница во фрейме выполняет ваш собственный скрипт и общается с панелью через `postMessage`: `{ "type": "hostpanel.preview.selection", "version": 1, "release": "...", "event": "ready" | "toggle" | "exit", "id": "..." }`, а от панели получает `{ type, version, "event": "state", "active": bool, "selected": [ids] }`. Кнопка выбора появляется только после `ready`. `id` задаёт путь через точки из букв и цифр, не более 128 символов и не более 20 на один выбор. **Сообщение представляет собой заявление, и ему никогда не доверяют:** панель принимает его только из окна собственного фрейма, строго в такой форме, с названием релиза, о котором сообщает ваш маршрут, из источника из списка, а `toggle` только пока режим включён; любой скрипт во фрейме всё равно может отправить такое сообщение. Поэтому ваш `route` получает `{ "releaseId", "ids" }` и отвечает `{ "items": [{ "id", "label" }] }` с идентификаторами, которые он действительно знает, а панель рисует только эти подписи. Следующее сообщение чата несёт `"selection": { "releaseId", "ids" }`, которое ваш сервер должен проверить ещё раз; не берите никакой текст из фрейма. Чат, принимающий выбор, может также нести `selectionActions` (`[{ "label", "text"? }]`): кнопки, которые видны, пока что-то выбрано; каждая пишет свой `text` или, если его нет, `label` в начало сообщения, а читатель дописывает и отправляет его сам. Считайте `ids` и `releaseId` недоверенным вводом в обоих маршрутах: они приходят из скрипта страницы, что бы ни проверила панель до этого, поэтому проверяйте их по своим данным и никогда не используйте как путь, фрагмент запроса или текст для модели без такой проверки. Выбор очищается при смене релиза. Затем панель игнорирует фрейм, пока он снова не скажет `ready`, поэтому **страница во фрейме должна снова отправить `ready` после смены релиза** (новый документ делает это при загрузке; страница, обновляющаяся на месте, должна отправить его сама), иначе кнопка выбора остаётся скрытой. «Повторить» (`resend`) отправляет тот же выбор, пока его релиз находится в предпросмотре; когда релиз сменился, панель ничего не отправляет, сообщает читателю, что страница изменилась и нужно выбрать заново, и оставляет текст в поле сообщения, потому что сообщение без своего выбора охватило бы больше, чем выбрал читатель. Панель читает релиз только тогда, когда читает блок, поэтому **ваш маршрут чата должен отклонять `releaseId`, которого больше нет в предпросмотре, ответом с проблемой и до любых изменений**: проверка панели является любезностью, а держится ваша. Один предпросмотр на документ может объявлять `selection`, поскольку заявление не говорит, какой предпросмотр его сделал. Неверная форма, второй предпросмотр с выбором или выбор в чате без выбора в предпросмотре даёт `PLUGIN_VIEW_SELECTION_INVALID`.

**Ссылки на собственные сайты читателя.** Плагин публикуется один раз и работает на каждой установке, поэтому не может перечислить
домены каждой. Блок ссылки (link) (и ссылка в карточке чата) может также указывать на origin `https` домена из собственных
активных услуг хостинга читателя по тому же правилу, что и предпросмотр ниже: только для продукта, который оператор привязал к
виджетам слотов вашего плагина, в том виде, как домен был введён при заказе (с именем `www`), только для читателя, которому разрешено видеть услуги, и никогда для
собственного origin панели. Тот же список доступен представлению виджета слота. Поэтому ссылке «открыть рабочий сайт» или «открыть предпросмотр стенда» не
нужна запись в `externalOrigins` для сайтов, размещённых на этой установке; перечисляйте origin только для адреса вне её. У
панели администратора нет учётной записи читателя, поэтому там действуют только origin из манифеста. Ваш плагин не может ничего из этого изменить.

**Что можно встраивать во фрейм.** Адрес, который возвращает маршрут, показывается, только когда его origin должен быть одним из
`externalOrigins` вашего манифеста (чистый origin `https`) или домен из собственных активных услуг хостинга читателя для продукта, который
оператор привязал к виджетам слотов вашего плагина, в том виде, как домен услуги был введён при заказе (с именем `www`, и только для
читателя, которому разрешено видеть услуги; `productIds` из вашего манифеста не учитываются, отсутствие привязки означает отсутствие доменов, а собственный
origin панели никогда не входит в список). Всё остальное ничего не показывает, без сообщения, и ваш плагин не может
это изменить: хост пишет список для каждого читателя, и тот же список сужает `frame-src` страницы, поэтому браузер отклоняет
и любой другой фрейм.

**Закрытый предпросмотр на собственном имени хоста.** Плагин, который отдаёт предпросмотр под фиксированным именем ниже домена
сайта, например `preview.example.com` для сайта на `example.com`, объявляет эту метку в манифесте:
`"frameSubdomains": ["preview"]` (нужны SDK 3.21.0 или новее и хост 0.13.0 или новее). Тогда хост разрешает также
`https://preview.<домен>` для каждого домена из списка выше, и только для них: метка присоединяется к собственным привязанным
доменам услуг читателя, никогда к домену, который называет ваш плагин (сохранённый `www.` сначала отбрасывается). Каждая запись —
одна DNS-метка: от 1 до 63 строчных букв, цифр и внутренних дефисов, без точки и подстановочного знака, не более 10, без повторов;
всё остальное отклоняется при установке с `PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID`. Эти origin также являются origin для ссылок.
Более старый хост игнорирует это поле, поэтому задайте `minHostVersion`, если ваш предпросмотр от него зависит.

**В общей зоне именованный хост становится соседним именем.** Оператор, который выдаёт каждой услуге одну метку в зоне с
wildcard-записью DNS и сертификатом (`shop.sites.example.net` под `*.sites.example.net`), указывает эту зону в «Системные
настройки → Хостинг → Общие зоны». Имя `stage.shop.sites.example.net` было бы на два уровня глубже, а wildcard его не покрывает,
поэтому для такого домена хост встраивает также соседнее имя `https://shop-stage.sites.example.net` и принимает его как сайт
услуги. Не собирайте имя сами: прочитайте `PluginHostingCapabilities.SharedZones` и вызовите
`PluginCompanionHostnames.For(domain, "stage", zones)` (SDK 3.22.0, хост 0.15.0). Во всех остальных случаях он вернёт
`stage.<домен>`, то есть то же имя, которое проверяет хост.

**Источник, в котором читатель работает.** Источник может быть не только изображением сайта, но и, например, админкой собственного
сайта читателя. Укажите `"interactive": true`, и фрейм сохранит собственный origin страницы (`allow-same-origin`): её сессия, хранилище
и запросы будут работать. Источник может также иметь `visibleWhen`, условие блока, и тогда он есть в переключателе, только пока оно выполняется (неудачное чтение условия ничего не меняет):

```json
{ "id": "admin", "label": "site.admin", "route": { "method": "get", "path": "/services/{serviceId}/site/admin-frame" }, "field": "url",
  "interactive": true, "visibleWhen": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "hasAdmin", "equals": true } }
```

Такой источник не может быть первым и не участвует в выборе элементов. Его маршрут читается только когда читатель выбирает источник, один раз
на каждый выбор и никогда при обновлении блока, поэтому он может отвечать одноразовой ссылкой для входа. Адресная строка показывает только
origin, кнопки открытия нет; новую вкладку предложите действием с `openUrlFrom`, потому что некоторые браузеры не дают сайту во фрейме войти. Ваша
страница должна разрешать в `frame-ancestors` панель и никого больше, а её сессионная cookie должна быть `Secure; SameSite=None; Partitioned`.
Более старый хост отклоняет оба поля, поэтому задайте `minHostVersion` равным `0.19.0`. Заметка такого источника стоит над фреймом, а не поверх него.

**Группы источников.** Если источники показывают две вещи, например сайт и его админку, каждую в рабочем виде и в предпросмотре, задайте
каждому источнику `"group": { "id": "admin", "label": "site.admin" }`. Тогда меню выбирает группу, а переключатель рядом показывает
источники этой группы; другая группа открывается на источнике с той же подписью, и читатель остаётся на рабочей стороне или в предпросмотре.
Группа есть либо у каждого источника, либо ни у одного, и у одного id группы одна подпись. Более старый хост отклоняет это поле, поэтому
задайте `minHostVersion` равным `0.20.0`.

**Фрейм имеет `sandbox="allow-scripts allow-forms"`.** Скрипты выполняются, но у фрейма непрозрачный origin: нет ни cookie, ни
хранилища самого сайта, нет всплывающих окон, нет навигации верхнего уровня, нет доступа к панели. Сайт, которому нужна собственная сессия,
будет выглядеть там как без входа, а сайт, запрещающий встраивание (`X-Frame-Options`, `frame-ancestors`), остаётся пустым, поэтому отдавайте
предпросмотр без этих заголовков.

На машине разработчика `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN=http://localhost:8088` в `docker/.env` (файл compose для разработки сопоставляет
её с `PluginPreview__DevelopmentHttpOrigins__0`, а `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN_2` с `__1` для второго адреса;
пусто означает отсутствие) разрешает точный origin `http` на хосте обратной петли. Вне окружения Development хост отказывается запускаться, если она задана.

## События чата {#chat-events}

Требуется SDK 3.2.0 или новее. Потоковый маршрут блока `chat` может отправлять эти события (`PluginChatEvents`) наряду с текстом
ответа, чтобы читатель видел, что произошло, не выискивая это в абзаце. Текст простой и уже на языке читателя. События `error` и `done`
остаются за хостом. Сам текст ответа (`delta`, `message`, строка ассистента в `history`) может
использовать небольшое подмножество Markdown: абзацы, заголовки `#`, списки `-` и `1.`, блоки кода, `**жирный**`, `*курсив*` и
`` `code` ``. HTML и ссылки Markdown в нём остаются простым текстом; ссылку отправляйте событием `link`.

Сам блок принимает `send` (потоковый маршрут `post`) и, по желанию, `history` (маршрут `get`, отвечающий строками `{ "role": "user" | "assistant", "text", "links"? }`), `placeholder`, `maxLength` (самое длинное сообщение), `assistant` (`{ "label" }`, имя, которым подписан каждый ответ, рядом с иконкой плагина (`icon` в манифесте) или общим знаком, если иконки нет), `intro` (`{ "title", "text" }`) и `suggestions` (`[{ "label", "text"? }]`): пустой чат показывает вступление и подсказки, а нажатие на подсказку отправляет её `text` или, если его нет, `label`. В `refresh` перечислены id блоков, которые панель читает заново, когда ход закончился, успешно или нет. Помимо событий ниже, `status` (`{ "text" }`) сообщает, что вы делаете сейчас, и показывается внутри ответа, пока он пишется, а `link` (`{ "text", "url" }`) прикрепляет к ответу ссылку по правилу блока ссылки: `url` содержит либо путь относительно хоста (один ведущий `/`, не `//`, не `/api` и не что-либо под ним, без обратной косой черты и управляющих символов), либо абсолютный адрес `https` без данных пользователя на одном из разрешённых источников страницы (`externalOrigins`, а в клиентской панели ещё и источники `https` собственных привязанных услуг читателя). Любой другой адрес (`http:`, `javascript:`, протокол-относительный или чужой источник) проверяется при получении события, и ссылка опускается, а текст ответа остаётся. Панель хранит набранное читателем во вкладке, пока не придёт ответ, и возвращает текст в поле, если на отправку ответа не было.

```json
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "running" } }
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "done" } }
{ "event": "result", "data": { "tone": "success", "title": "Published", "text": "Your site is live.", "actions": [
  { "label": "Open site", "href": "https://example.com/" },
  { "label": "Roll back", "route": { "method": "post", "path": "/services/{serviceId}/site/rollback" }, "confirm": "Roll back?" } ] } }
{ "event": "issue", "data": { "text": "The build failed: the theme is missing." } }
```

- `step` задаёт одну строку списка в ответе; повторная отправка её `id` (или её `label`, если нет `id`) обновляет строку.
  `state` равен `running`, `done` или `failed`.
- `result` задаёт карточку. `tone` равен `info` (по умолчанию), `success`, `warning` или `danger`; нужен хотя бы один из `title` и `text`.
  Не более 5 `actions`, каждое с `label` и ровно одним из `route` (один из ваших собственных, вызываемый через хост, поэтому
  необъявленный маршрут или отсутствующее разрешение отклоняются как обычно) или `href` (по правилу блока ссылки).
  Карточка остаётся в беседе после того, как то, что она предлагает, изменилось, поэтому у действия может быть `visibleWhen`: то же
  условие, что у блока представления, кроме того, что в событии список значений записывается как `equalsAny` (запись C# не может иметь член
  с именем `equals`): `{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "publishVersion",
  "equalsAny": [5] }`. Маршрут указывает ваш собственный маршрут `GET`, который страница может заполнить, `field` задаёт путь через точки, а
  `equalsAny` содержит от одной до 20 строк, чисел, булевых значений или `null`; действие показывается, только пока поле строго равно одному
  из них. Панель читает его при отрисовке карточки и снова всякий раз, когда блок, названный в `refresh` чата, читается
  заново (после хода и после действия карточки), и скрывает действие, пока оно читается, при сбое чтения и
  когда условие не выполняется. Это относится к действию с маршрутом, с `href` и с `resend` в равной мере. Без него действие
  показывается всегда. Условие, которое панель не может прочитать, убирает действие, поскольку кнопка, которая должна скрываться, никогда не должна показываться.
  Актуальность вызова по-прежнему определяет ваш маршрут: условие является любезностью по отношению к читателю, а не проверкой.
  Строка, в которой не осталось видимых действий, тоже скрывается.
- `issue` описывает ваш собственный сбой в тоне danger. Поток продолжается; завершите его, когда закончите.

Панель игнорирует событие, которое не может прочитать. **Stop** отменяет поток: срабатывает токен вашего перечислителя (`EnumeratorCancellation`),
и больше ничего не отправляется. Stop ничего не откатывает, поэтому следите за токеном и оставляйте свою работу в согласованном состоянии.

## Как сделать плагин выгружаемым {#unloadable}

Хост загружает каждый плагин в собственный выгружаемый `AssemblyLoadContext`. Когда администратор обновляет или удаляет
плагин, хост дожидается завершения его вызовов (идущим вызовам даётся `Plugins__DrainSeconds` секунд), отбрасывает
экземпляр и выгружает контекст, так что новую версию можно загрузить без перезапуска сервера. .NET выгружает контекст
только тогда, когда на его типы ничто снаружи больше не ссылается, поэтому плагин, который за что-то держится, оставляет
старую версию в памяти, и хосту приходится вернуться к перезапуску. Чтобы плагин оставался выгружаемым:

- **Никаких статических ссылок на объекты хоста, переживающие вызов.** Не сохраняйте сервисы хоста, контекстные объекты
  SDK, логгеры, экземпляры `HttpClient`, делегаты и задачи в `static`-полях, статических событиях и синглтонах. Берите
  нужное из конструктора или вызова и отпускайте, когда вызов закончился.
- **Никаких потоков и таймеров, оставшихся после вызова.** Не запускайте `Thread`, `Timer`, цикл в `Task.Run` или
  фоновую `Task`, которые переживут вызов, и не оставляйте ничего подписанным на событие хоста или глобальный объект
  (в том числе хуки `AppDomain`, `ThreadPool` и `Console`). Останавливайте то, что запустили, и учитывайте токен отмены.
- **Ничего не держите живым после освобождения экземпляра.** `Dispose` (или `DisposeAsync`) должен освободить всё, что
  создал экземпляр: отписать обработчики, отменить и дождаться собственной работы, закрыть соединения и очистить кэши,
  лежащие в статическом состоянии.
- **Никогда не кладите в пакет `Hostpanel.Sdk.dll`.** Плагин должен использовать SDK, уже загруженный хостом. Пакет со
  своей копией отклоняется, а вторая копия типов SDK ещё и привязала бы плагин к старому контексту загрузки.

Плагин, который нельзя выгрузить, всё равно работает. Тогда хост применяет обновление, перезапустившись сам, а администратор может
использовать **Перезапустить сейчас** для изменения, которое не было применено. Случаи, в которых перезапуск нужен всегда (идентификатор плагина никогда не загружался,
размещаемый плагин, изменившийся тип плагина или возможность endpoints, истёкшее время ожидания), перечислены в разделе
[Применение изменений плагина без консоли](../payments/plugins.md#applying-a-plugin-change).

## Упаковка {#package-it}

Структура папки внутри ZIP:

```
plugin.json                                ← at the root
MyCompany.Hostpanel.Plugins.MyGateway.dll  ← your assembly
plugin.sig                                 ← signature file (required on production servers)
```

**Именование сборок.** Префикс `Innovayse.Hostpanel.` принадлежит хосту, поэтому пакет, содержащий DLL с таким префиксом, отклоняется. Единственное исключение составляет пространство имён плагинов `Innovayse.Hostpanel.Plugins.<Name>` (например, `Innovayse.Hostpanel.Plugins.Stripe.dll`): так называются официальные плагины, и оно всегда допускается в пакете. Граница определяется точкой после `Plugins`: `Innovayse.Hostpanel.PluginsX.dll` и `Innovayse.Hostpanel.Plugins.dll` по-прежнему считаются именами хоста и отклоняются. Ни одна сборка хоста никогда не называется в пространстве имён плагинов (это охраняет архитектурный тест), поэтому плагин не может подменить ни одну из них. Сторонние плагины сохраняют свой префикс, например `MyCompany.MyGateway`.

**Не** включайте сборку SDK (`Hostpanel.Sdk.dll`) и любую сборку, которую хост уже предоставляет. Сервер отклоняет пакеты, содержащие сборку хоста (`PLUGIN_HOST_ASSEMBLY_REFUSED`). Давайте своим сборкам имена, которые не использует ни один другой плагин: пакет также отклоняется (`PLUGIN_ASSEMBLY_CONFLICT`), если имя одного из его файлов DLL или EXE, сравниваемое без учёта регистра, уже поставляется другим установленным или подготовленным плагином, потому что загрузчик привязал бы оба плагина к одной копии. Правило охватывает каждую DLL в пакете, включая общие сторонние библиотеки (библиотека JSON или HTTP, которую поставляют два плагина, тоже считается): если другой установленный плагин уже поставляет библиотеку с таким именем, выберите другое имя сборки или объедините библиотеку со своей сборкой. Обновление плагина с тем же `id` никогда не конфликтует с самим собой. Дубликат `id` плагина пропускается при запуске без ошибки: побеждает первая загруженная версия (встроенные плагины загружаются раньше загруженных вручную).

### Подпись пакета {#sign-the-package}

Пакеты, загружаемые вне окружений Development и Testing, должны быть подписаны. Чтобы пропустить проверки подписи, откройте **Плагины** в панели администратора, перейдите на вкладку **Настройки** и включите **Разрешить плагины без подписи**. Инструмент `PluginSigner` входит в репозиторий Hostpanel (`backend/tools/Innovayse.Hostpanel.PluginSigner`), а не в SDK. Запускайте его на **распакованной папке** до упаковки в ZIP. Инструмент использует `Hostpanel.Sdk.Packaging` (3.1.0) для формата подписи, поэтому подпись, которую он пишет, проверяется тем же кодом, с которым устанавливает хост, а ваш конвейер может вызывать `PluginSigner` и `PluginSignatureValidator` из этого пакета, чтобы проверить подписанную папку перед релизом.

Создайте пару ключей. Файл ключа содержит закрытый ключ в кодировке base64; храните его вне любого рабочего дерева git (инструмент отказывается подписывать, если файл ключа находится внутри него):

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen my-key.key
```

Подпишите папку плагина:

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- sign ./MyCompany.Hostpanel.Plugins.MyGateway my-key.key my-key-id
```

Команда записывает `plugin.sig` в папку. Упакуйте папку в ZIP после подписи.

Оператор должен добавить соответствующий открытый ключ в `PluginSigning:OperatorKeys` в окружении своего развёртывания, иначе пакет будет отклонён с `PLUGIN_SIGNATURE_KEY_UNKNOWN`. Обновляя плагин, подпишите новую папку заново перед повторной упаковкой: обновление перепроверяет подпись, и сервер отклонит устаревший или отсутствующий `plugin.sig`.

## Тестирование {#test-it}

Пишите модульные тесты своего шлюза с подменённым HTTP-клиентом, чтобы ни одному тесту не требовался настоящий платёжный провайдер.

Для ручного сквозного теста:

<Steps>
<li>

Запустите локальный стек Hostpanel (см. [Локальная разработка](/ru/developers/local-dev)).

</li>
<li>

Соберите свою библиотеку классов в Release, подпишите папку с результатом через `PluginSigner`, упакуйте в ZIP и загрузите ZIP кнопкой **Загрузить плагин** на вкладке «Установленные» страницы «Плагины». В окружениях Development и Testing неподписанные пакеты загружаются без какого-либо переключателя. На других серверах откройте **Плагины** в панели администратора, перейдите на вкладку **Настройки** и включите **Разрешить плагины без подписи**, чтобы пропустить проверку подписи.

</li>
<li>

Перезапустите сервер с помощью баннера «Требуется перезапуск».

</li>
<li>

Перейдите в **Интеграции**, найдите карточку своего плагина, нажмите **Настроить →**, введите тестовые учётные данные, сохраните и включите.

</li>
<li>

Создайте тестового клиента, выставьте счёт и оплатите его. Убедитесь, что платёж появился в **Журнале транзакций шлюза**. Если проверка подписи не проходит, загрузка отклоняется с `PLUGIN_UNSIGNED`.

</li>
</Steps>

## Публикация для других {#share-it}

Используйте семантическое версионирование (`major.minor.patch`). Добавляйте список изменений, чтобы операторы знали, что изменилось. Операторы устанавливают плагин через менеджер плагинов, загружая ZIP.

<Callout type="danger">
Никогда не вставляйте действующие учётные данные (ключи API, секреты) в скриншот, issue или pull request. Используйте тестовые учётные данные или замаскируйте их.
</Callout>
