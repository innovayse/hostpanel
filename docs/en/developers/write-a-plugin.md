---
title: Write a plugin
description: "Write a Hostpanel plugin as a .NET class library on the SDK: payment and provisioning plugins, the plugin.json manifest, packaging and tests."
keywords: "write plugin, hostpanel sdk, payment plugin, provisioning plugin, plugin manifest"
---

# Write a plugin

A plugin is a .NET class library that references the Hostpanel SDK and adds a payment gateway, a provisioning module, a domain registrar or another capability. The plugin never references the Hostpanel host directly, only the SDK.

## Before you start

The SDK project lives at `backend/src/Hostpanel.Sdk` in the repository. Reference it from your class library, or reference the built `Hostpanel.Sdk.dll` directly. This guide is written for Hostpanel.Sdk 3.18.0, the version this release ships. Build against a 3.x version that is not newer than the host's: a package built against an older SDK major is refused with `PLUGIN_SDK_ASSEMBLY_OUTDATED`, and one whose `sdkPackageVersion` is newer than the SDK the host ships is refused with `PLUGIN_SDK_NEWER_THAN_HOST`. The SDK repository also publishes a second package, `Hostpanel.Sdk.Packaging`, versioned in step with the SDK (3.18.0). It holds the checks the host runs on a package, so you can run them on your own build before you upload it: the signature format and verification, the plugin id and version rules, reserved assembly names, the archive limits and path checks, the icon check and the structural manifest rules. Reference it from your build or release tooling only, never from the plugin assembly itself. The plugins published in the [plugin marketplace](https://plugins-hostpanel.innovayse.com), each in its own `hostpanel-<name>` repository, are reference implementations; read their code before writing your own.

### Name the project

Name a plugin project `<Company>.Hostpanel.Plugins.<Name>`, the .NET plugin convention `<Company>.<Product>.<Type>.<Name>` (as in `Serilog.Sinks.Console`). The project, its folder, its assembly and its root namespace all carry that name, and its test project adds `.Tests`. Innovayse's own plugins are `Innovayse.Hostpanel.Plugins.<Name>`, with tests in `Innovayse.Hostpanel.Plugins.<Name>.Tests`, each in its own repository named `hostpanel-<name>`.

The plugin `id` in `plugin.json` is not part of the name and never changes when a project is renamed: the host keys the plugin's stored settings and data by it.

## Plugin types

The `PluginType` enum defines what a plugin can be:

| Type | Value | Covered in this guide |
|------|-------|-----------------------|
| `Provisioning` | 0 | Yes: see below |
| `Payment` | 1 | Yes: see below |
| `Registrar` | 2 | Yes: see "Registrar plugins" |
| `Identity` | 3 | Listed only |
| `Fulfilment` | 4 | Listed only |
| `Hosted` | 5 | Listed only |
| `App` | 6 | Listed only |

## A payment plugin

Inherit `PaymentGatewayBase` and implement `IPaymentPlugin` from `Hostpanel.Sdk.Plugins.Payment`.

### Required members

| Member | Description |
|--------|-------------|
| `string CurrencyCode` | ISO 4217 numeric currency code this gateway settles in (e.g. `"840"` for USD, `"051"` for AMD) |
| `Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)` | Start a payment session and return a redirect URL |
| `Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)` | Poll the gateway for the current state |
| `Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)` | Issue a refund; return the gateway's refund reference |

### Types

**`PaymentInstruction`** properties: `OrderNumber`, `AmountMinor`, `ReturnUrl`, `Description`, `Language`, `SavePaymentMethod` (SDK 3.5.0 or later, `false` by default).

**`PaymentSession`** properties: `GatewayOrderId`, `RedirectUrl`, `FormPost` and `Kind` (`PaymentSessionKind`; SDK 3.7.0 or later, `Redirect` by default). See [Choosing the session kind](#session-kinds).

**`GatewayPaymentStatus`** properties: `State` (`GatewayPaymentState`), `TransactionId`, `RawStatus`, `AmountMinor`, `Currency` (ISO 4217 numeric), `SavedMethod` (SDK 3.5.0 or later, `null` by default).

`AcceptsCurrency(string currencyNumeric)` has a default implementation that compares against `CurrencyCode`; override it only when the gateway accepts currencies other than its settlement currency.

**`GatewayPaymentState`** enum: `Pending` (0), `Paid` (1), `Declined` (2), `Reversed` (3). Return `Reversed` only when the gateway itself says a payment it reported as paid was taken back (it failed after confirmation, or the payer charged it back); a refund, a cancellation or an unknown session stays `Declined`. For a payment the host never recorded, `Reversed` is read as `Declined`.

### Choosing the session kind {#session-kinds}

`CreatePaymentAsync` answers a `PaymentSession`, and a session is exactly one `PaymentSessionKind` (SDK 3.7.0 or later for the form post and the browser step):

| Kind | When | What the plugin fills | What the host does |
|------|------|-----------------------|--------------------|
| `Redirect` | the gateway has a hosted page opened with a plain GET (the default) | `RedirectUrl` | sends the payer to the address; reads the status when the payer comes back |
| `FormPost` | the hosted page is opened with a POST that carries a token or other fields | `FormPost` (action and fields) | renders the form and submits it for the payer |
| `BrowserStep` | the payer finishes a step in the browser (a card field that produces a nonce) before the payment can be charged | `RedirectUrl` (the page of the step) and `Kind` | sends the payer to the page, waits for the return request, hands its parameters to the plugin and only then reads the status |

Choose the redirect whenever the gateway offers one. For a **form post** the plugin only describes the form: the host applies the rules of `PaymentFormPost` and `PaymentFormPostLimits` (an absolute `https` action without user info or line breaks, at most 64 fields, names up to 128 and values up to 8192 characters, an action up to 2048), builds the form with names and values as properties, never as markup, and submits it. A form that breaks a rule is a failed payment: nothing is stored on the invoice and, when the plugin implements `IPaymentCancelPlugin`, the order it just registered is cancelled.

### Completing a payment from the return request {#payment-return}

A plugin that answers `BrowserStep`, or that needs a value only the payer's browser has when it comes back (a payer id in the return address), implements `IPaymentReturnPlugin` beside `IPaymentPlugin` and lists `paymentReturn` in `capabilities`. A `BrowserStep` session from a plugin without the interface is a failed payment.

The payer returns to the panel's result page, which posts the other query parameters of the return request to the host. The host then calls `CompleteAsync(gatewayOrderId, returnParameters, ct)` and, after it, `GetStatusAsync`; the status decides what the payer is told, never the value `CompleteAsync` answered. The host chooses which names reach the plugin and keeps within `PaymentReturnLimits`: names are compared ordinally, the first value of a repeated name wins, and a set with more than 32 parameters, a name over 64 characters or a value over 2048 characters is refused with a 400 before the plugin is called, so the plugin never sees part of a set. Credentials, cookies and headers are never passed. The values come from the payer's browser, so check them against the gateway and never trust them for the amount or the order. The route the result page posts them to for an order (`POST /api/orders/{id}/gateway-payment/complete`) is anonymous, because a guest checkout has no sign-in: only the order's payment token guards it, and anyone who holds it can send any names and values. The plugin must therefore verify every value it acts on with its gateway and treat what arrives as a claim. `CompleteAsync` is called again when the payer returns twice, so it must be idempotent. It is not called for an invoice that is already paid, nor by the reconciliation job, which only reads the status. A plugin that throws leaves the status unread and the payer is told the gateway is unavailable; the reconciliation job settles the payment later if the gateway took it.

### Keeping the payer's method with a payment {#save-payment-method}

A payment plugin that implements `IStoredCredentialPlugin` and declares the `storedCredentials` capability can keep the
method the payer pays with, so the host can charge it later. This needs SDK 3.5.0 or later.

Checkout lists such a plugin with `supportsStoredCredentials` set to `true` and offers the signed-in client a box to save
the card, with the consent wording. When the client ticks it, the host first makes sure the gateway customer exists
(`EnsureCustomerAsync`), then registers the payment with `PaymentInstruction.SavePaymentMethod` set to `true`, and records
the client's consent for that payment together with the wording version, the address and the browser of the request. The
plugin sends the gateway's own "store this method" request with the payment.

When `GetStatusAsync` reads the payment as `Paid`, it returns the stored method in `GatewayPaymentStatus.SavedMethod`. This
is the same `SavedMethod` that `ListMethodsAsync` returns, so the method is charged the same way later. The host binds it
to the consent of that payment in the save that settles the invoice, and it appears among the client's saved methods.

- Return `SavedMethod` only with the `Paid` state, and the same method on every read of the same payment.
- A plugin that does not support the flag ignores it and returns no method. The host treats that as "not saved", never as a failure of the payment.
- The client of the invoice can ask to save a method when signed in, and a user linked to the account only with the permission to view and pay invoices. A guest checkout pays as before, without the option.
- Return the saved method from `ListMethodsAsync` for the customer as well: the host reads the brand, the last four digits and the expiry from that list, and shows a bound method the list does not return as unavailable.

### Reading settings

Call `GetConfig(key)` (from `PaymentGatewayBase`) to read a setting. Settings are stored as `integration:{pluginId}:{key}` in the application configuration and are written by the admin Integrations page.

```csharp
public string? GetBaseUrl() => GetConfig("gateway_url");
```

A setting with a `default` in `plugin.json` reads as that default until the admin saves a value, and a blank saved value falls back to it too. The default also satisfies `required`, and the admin form shows it in the field. A secret's default is never sent to the panel.

### Redirects on the plugin's HTTP client {#http-redirects}

The host does not follow redirects on any HTTP client it hands to a plugin: the client named after the plugin id and the factory's unnamed client. A 3xx reply reaches the plugin as it is, with its `Location` header, because a client that followed it would resend the plugin's authorization header, and for some handlers its body, to whatever address the reply names. Decide for yourself: send a key or a token only to the host you built the address for, and when a reply names a new address check its scheme, host and port (and that it is `https`) before you send a request to it, with the credential again only if they are the same. This is the rule of SDK 3.7.0; `PluginHttpContract.AssertRedirectIsNotFollowedAsync` checks it in the plugin's own tests.

### Keeping data between calls

`CreatePaymentAsync`, `GetStatusAsync` and `RefundAsync` are separate calls, and a gateway may need something from one in the next (an order id, a cursor). Take `IPluginStore` in the plugin's constructor, next to the `IConfiguration` the host passes:

```csharp
public MyGateway(IConfiguration configuration, IPluginStore store) : base(configuration)
{
    _store = store;
}
```

The host provides it when it activates the plugin. It is plugin wide: scoped to your plugin id and to no client, with the same key rules and size limits as `call.Store`, and it is removed with the plugin's data when the plugin is removed and its data purged. It never reaches another plugin's values or any client's values; data about one client belongs in `call.Store`, which is bound to the call's client. The store is the same data as the call store of an admin call outside any client.

### Example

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

## A provisioning plugin

Implement `IProvisioningPanelPlugin` from `Hostpanel.Sdk.Plugins.Provisioning` for a hosting panel (add `IProvisioningPanelLoginPlugin` to give the account's login details), declare the `provisioningPanel` capability and list the panel's `serverModules` in the manifest. What the host calls and how it reads each answer is described under [Hosting panel plugins](#hosting-panel-plugins); the SDK's `ProvisioningContract` checks belong in your tests.

## The manifest (`plugin.json`)

Every plugin ZIP must have `plugin.json` at the root.

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Unique identifier: lower-case letters, digits and dashes, at most 64 characters. Must be stable across versions.' },
  { name: 'name', type: 'string', default: '', description: 'Display name shown in the Plugin Manager and Integrations.' },
  { name: 'version', type: 'string', default: '', description: 'Semantic version string, e.g. 1.0.0.' },
  { name: 'author', type: 'string', default: '', description: 'Author name shown on the plugin card.' },
  { name: 'description', type: 'string', default: '', description: 'One-line description shown on the plugin card.' },
  { name: 'type', type: 'string', default: '', description: 'Plugin type: Payment, Provisioning, Registrar, Identity, Fulfilment, Hosted or App.' },
  { name: 'category', type: 'string', default: '', description: 'Category used to group the plugin inside the Plugin Manager.' },
  { name: 'color', type: 'string', default: '', description: 'Hex colour for the plugin icon background, e.g. #0369a1.' },
  { name: 'icon', type: 'string', default: '', description: 'Optional image of the plugin: a path inside the package to an SVG or PNG file, for example icon.svg or assets/icon.png. Lowercase letters, digits, dot, hyphen and underscore, forward slashes, no leading slash, no .. segment, extension .svg or .png, at most 256 KiB. Omit it to show the colour block with the plugin initial.' },
  { name: 'entryPoint', type: 'string', default: '', description: 'Fully qualified class name of the class that implements the plugin interface.' },
  { name: 'sdkVersion', type: 'string', default: '', description: 'Manifest SDK version. The accepted value is 1.0. The assembly SDK major is checked separately and older majors are refused.' },
  { name: 'sdkPackageVersion', type: 'string', default: '', description: 'The Hostpanel.Sdk package version the plugin was built against. The Hostpanel.Sdk build step writes it, do not edit it. A host refuses an upload or registry install whose value is newer than the SDK it ships (PLUGIN_SDK_NEWER_THAN_HOST). minHostVersion may not be below the first host release that ships that SDK.' },
  { name: 'showInIntegrations', type: 'boolean', default: 'false', description: 'When true, the plugin appears as a card on the Integrations screen.' },
  { name: 'integrationsCategory', type: 'string', default: '', description: 'Category heading under which the card appears on the Integrations screen.' },
  { name: 'fields', type: 'array', default: '[]', description: 'Settings shown on the integration page, in order.' }
]" />

The `icon` file is checked when the plugin is installed and again when it is loaded. A path that leaves the package, a file that is missing (`PLUGIN_ICON_MISSING`), a file over the size limit, a `.png` that is not a PNG, and an SVG that is not well-formed XML or that holds a script, a `foreignObject`, an event handler attribute (`onload`, `onclick` and so on), a DOCTYPE, or a reference that leaves the image (an `href` that is not a `#fragment`, a `url(...)` that is not a `#fragment`, `@import`) are refused with `PLUGIN_ICON_INVALID`. The admin panel shows the image where it shows the colour block; the host serves it from `GET /api/admin/plugins/{id}/icon` with `X-Content-Type-Options: nosniff` and a policy that blocks script and every fetch.

The fields above cover manifest version 1. A manifest without `manifestVersion` is version 1; the host accepts `1` and `2` and refuses any other value (`PLUGIN_MANIFEST_VERSION_UNKNOWN`). `version` must be a strict `major.minor.patch` version. Manifest version 2 (`"manifestVersion": 2`) adds the members below.

### Manifest v2 members

<SettingTable :settings="[
  { name: 'manifestVersion', type: 'number', default: '1', description: 'Set to 2 to use the members below.' },
  { name: 'settings', type: 'array', default: '[]', description: 'Typed settings an administrator fills in. Supersedes fields; when settings is empty the host converts fields into settings.' },
  { name: 'capabilities', type: 'string[]', default: '[]', description: 'What the plugin can do, shown without activating it. Known names: storedCredentials (a payment plugin that also implements IStoredCredentialPlugin), paymentReturn (a payment plugin that also implements IPaymentReturnPlugin, SDK 3.7.0 or later), endpoints (the plugin class implements IPluginEndpoints; a plugin of any type that declares it gets the same client and admin routes, pages, menus and slots as an App plugin, and its public callbacks, see Callbacks from outside; an App plugin is served without declaring it), tax, and the hosting panel, virtual server and registrar names listed under Capabilities. It must agree with the interfaces the class really implements.' },
  { name: 'hostAccess', type: 'string[]', default: '[]', description: 'Kinds of access to a client hosting the plugin asks the host for. Known kinds: ssh, websites, databases and serviceConnection (websites and databases need SDK 3.9.0 or later, see Websites and databases on a client hosting; serviceConnection needs SDK 3.11.0 or later, see The server connection of a client service). The admin Plugins page shows each one a plugin declares. The sales kind (SDK 3.24.0, host 0.23.0) lets the plugin sell its own products, see Selling your own products.' },
  { name: 'locales', type: 'object', default: '{}', description: 'Texts by language code, then by key, for example the language en with the key menu.chat and the text Chat. A text key has at least two dot-separated parts, such as menu.chat. The en texts must define every key the manifest uses.' },
  { name: 'api', type: 'object', default: '{}', description: 'Routes the host forwards to the plugin: api.client and api.admin, each a list of routes.' },
  { name: 'ui', type: 'object', default: '{}', description: 'What the plugin adds to the panels: ui.client and ui.admin (menus and pages) and ui.slots (widgets in host slots).' },
  { name: 'sshAgentProfile', type: 'string', default: 'null', description: 'The id of the SSH key agent profile a hosting panel plugin ships in its own package (needs SDK 3.15.0 or later and the provisioningPanel capability), for example examplepanel. See SSH agent profile of a hosting panel plugin. The id is lower case letters and digits joined by single hyphens, at most 32 characters, and generic-linux belongs to the host and cannot be named.' },
  { name: 'tags', type: 'string[]', default: '[]', description: 'Optional keywords a plugin registry uses to let people find the plugin. Needs SDK 3.3.0 or later. At most 10 tags, each 2 to 30 lowercase letters, digits and hyphens with no leading #, and no tag twice. A bad list is refused with PLUGIN_MANIFEST_TAGS_INVALID.' },
  { name: 'externalOrigins', type: 'string[]', default: '[]', description: 'Optional. Web origins (scheme, host and port, such as https://example.com or https://*.example.com) that a link block of a plugin view may point at with an absolute https address, and that a preview block may frame (a pure https origin only). Leave it out when the plugin only links to sites hosted on the installation: see the section on links to sites the reader owns below.' },
  { name: 'frameSubdomains', type: 'string[]', default: '[]', description: 'Optional. Host labels (such as preview) a preview block may frame under the domains of the active services the reader owns on products bound to the plugin: preview with a site on example.com allows https://preview.example.com. Needs SDK 3.21.0 or later and host 0.13.0 or later. At most 10, each one lowercase DNS label with no dot or wildcard, none repeated; a bad list is refused with PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID.' },
]" />

Tags are plain keywords, written in the manifest like this:

```json
"tags": ["billing", "card-payments", "invoices"]
```

The host checks the list when the plugin is installed and when it is loaded, with the same rule the `Hostpanel.Sdk.Packaging` package runs on your build: a tag shorter than 2 or longer than 30 characters, one with an upper case letter, a space, a leading `#` or any character outside letters, digits and hyphens, a tag listed twice, or more than 10 tags is refused with `PLUGIN_MANIFEST_TAGS_INVALID`. A manifest with no `tags` is fine.

### Supported host versions and changelog

Any manifest version may carry these optional members. They need SDK 3.4.0 or later.

<SettingTable :settings="[
  { name: 'minHostVersion', type: 'string', default: '', description: 'The lowest Hostpanel version the plugin runs on, a strict major.minor.patch version such as 2.1.0. Leave it out for no lower limit.' },
  { name: 'maxHostVersion', type: 'string', default: '', description: 'The highest Hostpanel version the plugin is known to run on, in the same format and never below minHostVersion. Leave it out for no upper limit.' },
  { name: 'changelog', type: 'string', default: '', description: 'Short release notes for this version in Markdown, at most 4000 characters. Line breaks are kept.' }
]" />

```json
"minHostVersion": "2.1.0",
"maxHostVersion": "2.9.0",
"changelog": "Adds refunds.
Fixes the renewal date."
```

Both bounds are inclusive and compared in semantic version order, so a pre-release such as `2.1.0-rc.1` ranks below `2.1.0`. A bound that is not a valid version is refused with `PLUGIN_MANIFEST_HOST_VERSION_INVALID`, a `minHostVersion` above the `maxHostVersion` with `PLUGIN_MANIFEST_HOST_VERSION_RANGE_INVERTED`, and a longer changelog with `PLUGIN_MANIFEST_CHANGELOG_TOO_LONG`.

When an administrator uploads a package, the admin panel first shows what it asks for (each `hostAccess` kind and each capability, in words), the changelog and the supported versions, and installs it only after a confirmation. The host compares the range with the version it runs on every install path: an upload, a registry install and an upgrade of an installed plugin. Outside the range the install is refused with `PLUGIN_HOST_VERSION_OUT_OF_RANGE` (409) and nothing is unpacked or staged.

Wherever a label, title or description may be a text, write either a key of `locales` or plain text. A value shaped like a key (letters, digits, dashes and underscores in two or more parts separated by dots) is looked up in the `en` texts and refused when it is not defined (`PLUGIN_LABEL_KEY_MISSING`).

Each entry in `settings`:

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Setting key read with GetConfig(key).' },
  { name: 'label', type: 'string', default: '', description: 'Text shown for the setting.' },
  { name: 'type', type: 'string', default: '', description: 'Input kind: Text, Url, Select, Secret, Number, Boolean or Textarea. A Secret is stored encrypted and never returned by a read.' },
  { name: 'required', type: 'boolean', default: 'false', description: 'When true, the setting must be filled before the plugin can be enabled.' },
  { name: 'description', type: 'string', default: '', description: 'Help text shown under the setting.' },
  { name: 'default', type: 'string', default: '', description: 'Value used until the administrator sets one. Always written as text, for example 30 or true.' },
  { name: 'placeholder', type: 'string', default: '', description: 'Hint shown in an empty input.' },
  { name: 'min', type: 'number', default: '', description: 'Lowest value of a Number setting.' },
  { name: 'max', type: 'number', default: '', description: 'Highest value of a Number setting.' },
  { name: 'options', type: 'array', default: '[]', description: 'Choices of a Select setting, each an object with value (stored) and label (shown).' }
]" />

Each entry in `api.client` and `api.admin` is a route the host serves under `/api/client/plugins/{id}/...` and `/api/admin/plugins/{id}/ext/...`. The host checks sign-in, the caller's permission, CSRF and the rate limit before the plugin runs:

<SettingTable :settings="[
  { name: 'method', type: 'string', default: '', description: 'Get, Post, Put, Patch or Delete.' },
  { name: 'path', type: 'string', default: '', description: 'Path below the plugin prefix: a leading slash, then lowercase letters, digits, dashes and underscores, or {parameter} segments, for example /invoices/{id}. No empty segment and no .. segment. The same method and path may be declared once per area.' },
  { name: 'permission', type: 'string', default: '', description: 'Client routes only: a client permission name, or Any for every signed-in caller. An admin route declares none, because the admin area is guarded by the admin policy alone (PLUGIN_ADMIN_PERMISSION_DECLARED).' },
  { name: 'rateLimit', type: 'string', default: 'Default', description: 'Rate limit policy: Default, Strict (costly or sensitive routes, such as sending messages) or Heavy (rare, heavy work, such as an export).' },
  { name: 'streaming', type: 'boolean', default: 'false', description: 'When true, the route answers with a stream of server-sent events instead of one reply. A streaming route is also held to a concurrency cap.' }
]" />

`ui.client` and `ui.admin` each hold `menus` and `pages`. Each page:

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Page id, unique per area: 1 to 64 lowercase letters, digits, dashes and underscores, starting with a letter or digit.' },
  { name: 'path', type: 'string', default: '', description: 'Page path below the plugin prefix in the panel, with the same rules as an api path.' },
  { name: 'title', type: 'string', default: '', description: 'Page title.' },
  { name: 'view', type: 'string', default: '', description: 'Path inside the package of the view document that describes the page. The host renders it with its own components, so no plugin code runs in the browser.' },
  { name: 'permission', type: 'string', default: '', description: 'Client pages only: a client permission name, or Any. Not allowed on an admin page.' }
]" />

Each menu entry:

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Entry id, unique within the plugin.' },
  { name: 'label', type: 'string', default: '', description: 'Text shown in the menu.' },
  { name: 'page', type: 'string', default: '', description: 'Id of the page of the same area that the entry opens.' },
  { name: 'icon', type: 'string', default: '', description: 'Icon name: 1 to 64 lowercase letters, digits and dashes. Omit it for the default icon of the panel.' },
  { name: 'order', type: 'number', default: '0', description: 'Position in the menu, lowest first.' }
]" />

Each entry in `ui.slots` puts a widget into a slot the host offers. The slot list is versioned; the host offers `client.dashboard.cards` (no context), `client.service.tabs` (context key `serviceId`), `admin.client.panels` (`clientId`) and `admin.service.panels` (`serviceId` and `clientId`). A slot that is not listed, or a context key the slot does not offer, is refused.

<SettingTable :settings="[
  { name: 'id', type: 'string', default: '', description: 'Widget id, unique within the slot: lowercase letters, digits, dashes and underscores.' },
  { name: 'slot', type: 'string', default: '', description: 'Slot id, one of the four above.' },
  { name: 'view', type: 'string', default: '', description: 'Path inside the package of the view document that describes the widget.' },
  { name: 'title', type: 'string', default: '', description: 'Title shown with the widget.' },
  { name: 'order', type: 'number', default: '0', description: 'Position among the widgets of the slot, lowest first.' },
  { name: 'permission', type: 'string', default: '', description: 'Client slots only: a client permission name, or Any.' },
  { name: 'productIds', type: 'number[]', default: '[]', description: 'Products the widget is bound to; it shows only where the slot service belongs to one of them. Empty shows it for every product. An administrator can change the binding on the page of the plugin, in its Settings tab.' },
  { name: 'contextKeys', type: 'string[]', default: '[]', description: 'Context the widget needs from the slot. The host verifies the keys for the caller and passes only these to the plugin.' }
]" />

### Callbacks from outside

A payment gateway calls the panel server to server, with no signed-in user: a card webhook, a pre check and confirmation, a bank result URL. A plugin that implements `IPluginEndpoints` can receive these through a public door, with no gateway code in the host. This is open to a plugin of any type: a payment plugin lists `"capabilities": ["endpoints"]` in its manifest and its class implements `IPluginEndpoints` beside `IPaymentPlugin`; an App plugin needs no capability. The capability opens this door only. The `api.client` and `api.admin` routes, pages, menus and slots of a plugin that is not an App plugin are not served, whatever it declares. A manifest that lists `endpoints` while its class does not implement `IPluginEndpoints` is refused at load with `PLUGIN_ENDPOINTS_NOT_IMPLEMENTED`, and a plugin that does not list it answers its callbacks with the same `404 PLUGIN_ROUTE_NOT_FOUND` as an unknown plugin.

Declare each callback in `api.callbacks`, a list of routes with the same `method` and `path` rules as `api.client` (a `permission` is not allowed, and neither is `streaming`; `rateLimit` is ignored, because the door has its own limit):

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

The host serves them under `/api/plugins/{id}/callback/...`, so the second route above is `POST /api/plugins/{id}/callback/confirm/result`. Give that address to the gateway.

What the host does:

- It answers only a declared callback of an installed and enabled plugin. An unknown plugin, a switched-off or unconfigured one, an undeclared path and a wrong method all answer the same `404 PLUGIN_ROUTE_NOT_FOUND`, so the door never tells what is installed. The routes of `api.client` and `api.admin` are not reachable through it.
- There is no sign-in and no CSRF header. The plugin gets `call.Area == PluginArea.Callback`, no client reference, no permissions, a fixed caller reference `callback` and the plugin-wide store.
- The body is passed on byte for byte, never parsed or re-serialised, so a signature over it still verifies. `call.Headers` holds an allow-list of the request headers, exactly as received (see below), and `call.Query` the query string.
- A callback may answer with `PluginReply.Raw(status, body, contentType)`, for gateways that expect a plain answer such as `OK` as `text/plain`: the bytes, status and media type are written as given, with `X-Content-Type-Options: nosniff`. A raw reply is accepted on a callback only (on a client or admin route it is a plugin fault, `PLUGIN_FAILED`), its media type must be `text/plain`, `application/json`, `application/xml`, `application/x-www-form-urlencoded` or `text/html` (anything else, script included, is `PLUGIN_FAILED`), and its body is held to `PluginApi__MaxBodyBytes`. Every raw reply that is not HTML also carries `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`.
- A callback may answer an HTML page with `PluginReply.Raw(200, bytes, "text/html; charset=utf-8")`, so a gateway can serve its checkout page (a browser step, for example). The page is written under a strict policy the plugin cannot change: nothing loads, connects, posts a form or opens a frame except to the exact `https` origins its manifest lists in `externalOrigins` (a wildcard or an `http` origin names none), the page cannot be framed, has no base address and runs sandboxed (scripts and forms allowed, without the origin of the panel, so it cannot reach the panel's session or storage). It is never cached and sends no referrer, because its address can carry a payment token. Its inline script and style run; a script it loads must come from a listed origin.
- A callback may answer with `PluginReply.Redirect(location, status)` (301, 302, 303, 307 or 308; 303 by default), for example to send the payer who returns from the gateway's page on to the page that shows the result. The host writes the status and a `Location` header and no body, never cached and with no referrer. A redirect is accepted on a callback only (on a client or admin route it is a plugin fault, `PLUGIN_FAILED`). The host checks the address again and is stricter than the SDK: it is either a path on the panel (one leading slash, never `//`, no dot segment, no encoded slash or backslash, never under `/api`) or an absolute `https` address with no user info and no port, on the origin of the client portal or on an origin the manifest lists in `externalOrigins`. It has no line break or other control character, no space, no character outside ASCII (percent-encode it), no fragment (`#`) and at most 2048 characters. Anything else is `PLUGIN_FAILED` and no `Location` is written. Never build the address from the request, a query parameter for example: an address outside the allowed ones does not pass anyway.
- Only these request headers reach `call.Headers`: `Content-Type`, `Content-Length`, `User-Agent`, `Signature`, `Digest`, `Content-Digest`, `Date`, `Idempotency-Key`, `Webhook-Id`, `Webhook-Timestamp`, `Webhook-Signature`, and any `X-*` header except `X-Forwarded-*`, `X-Real-IP` and the host's own (`X-Language`, `X-Requested-With`, `X-Logout-Key`, `X-Service-Key`, `X-Renewed-Access-Token`). `Cookie`, `Authorization`, `Proxy-Authorization` and `Host` are never passed on. If your gateway signs a header that is not on this list, send it as an `X-*` header or put it in the body.
- The body is capped by `PluginApi__MaxBodyBytes` (413 `PLUGIN_REQUEST_TOO_LARGE` above it) and every request to the door is counted per caller address against `RateLimit__PluginCallback` (429 above it).
- A failure is logged with the plugin id only, never with a header, a query or a body.

What the plugin must do: verify the call itself (the gateway's signature, checksum or shared secret) before it trusts anything in it, using a secret from its own settings. Answer `PluginReply.Problem(400, ...)` or `403` for a call that does not verify, and a success reply for one that does; keep the work idempotent, because gateways deliver the same event more than once. Nothing in the host says the call is authentic.

A manifest that breaks one of these rules is refused at install and at startup with a `PLUGIN_*` manifest error code that names the offending member (`PLUGIN_CALLBACK_INVALID` for a callback that declares a permission or streams, `PLUGIN_ROUTE_PATH_INVALID` and `PLUGIN_ROUTE_DUPLICATE` for its path and repeats). Read `backend/src/Hostpanel.Sdk/Plugins/Manifest` for the exact types.

### Asking the host to read an order {#order-read}

A payment plugin whose callback learns that an order probably changed (a webhook, or the payer's return) can ask the host to read it now, instead of waiting for the host's own schedule. This needs SDK 3.11.0 or later, and it is optional, so check for it with a type test and do without it when the host lacks it:

```csharp
if (call.Host is IPluginHostPaymentApi payment)
{
    await payment.RequestOrderReadAsync(gatewayOrderId, ct);
}
```

The request is a hint, never proof: the plugin marks nothing paid. The host finds the order under the calling plugin's own id, calls `GetStatusAsync` and settles only from that answer, through the same path as the payer's return and the reconciliation job, so a repeat is safe and a wrong amount is refused as before. The host may ignore the request and never tells the plugin whether it read anything. It ignores an unknown order, an order of another plugin, a session a newer attempt replaced, an id that is empty, longer than 255 characters or has a control character, and more than `RateLimit__PluginOrderRead__PermitLimit` requests (6) for one order within `RateLimit__PluginOrderRead__WindowSeconds` (60). The plugin must work without it.

A status read never moves money. If the host reads an order of an invoice it already settled through the plugin and the gateway now answers `Declined` (the contract also uses it for a refund, a reversal and a charge back), it changes nothing on the invoice or the ledger, and tells staff once per payment session by email, unless the invoice already shows a refund of its own through that gateway.

A `Reversed` answer is the one exception. The host never acts on a callback or a webhook alone: it calls `GetStatusAsync` itself and reverses only when that answer is `Reversed` and the invoice is plainly Paid (no refund, credit note or refund in flight, not a credit top-up). It then records a reversal of what the gateway still holds as paid on the invoice, writes the matching ledger row, reopens the invoice as Unpaid, mails staff and the client, and clears the payment session, so a repeated callback, a second read or the reconciliation job cannot reverse the same payment twice. When the invoice is ambiguous, `Reversed` is handled like `Declined` above: nothing changes and staff are told once.

A refund the host asks for carries `RefundInstruction.TransactionId` (SDK 3.11.0 or later): the transaction id the plugin itself reported when the payment became paid, or `null` when the host holds only the order id.

### Capabilities

A version 2 manifest may list `capabilities`, each a name from the SDK's `PluginCapabilities`:

| Capability | Allowed on | Needs | The plugin class must also implement |
|------------|------------|-------|--------------------------------------|
| `storedCredentials` | `Payment` only | | `IStoredCredentialPlugin` |
| `paymentReturn` | `Payment` only | | `IPaymentReturnPlugin` |
| `endpoints` | any type | | `IPluginEndpoints` |
| `tax` | any type | | `ITaxPlugin` |
| `fulfilment` | any type | | `IFulfilmentPlugin`; the host tells it about paid, refunded and lapsed digital invoices (SDK 3.24.0, host 0.23.0). A `Fulfilment` plugin needs no capability |
| `provisioningPanel` | `Provisioning` only | | `IProvisioningPanelPlugin` |
| `provisioningPanelLogin` | `Provisioning` only | `provisioningPanel` | `IProvisioningPanelLoginPlugin` |
| `provisioningPanelPackages` | `Provisioning` only | `provisioningPanel` | `IProvisioningPanelPackagesPlugin` |
| `provisioningPanelAccount` | `Provisioning` only | `provisioningPanel` | `IProvisioningPanelAccountPlugin` |
| `virtualServer` | `Provisioning` only | | `IVirtualServerPlugin` |
| `virtualServerList` | `Provisioning` only | | `IVirtualServerListPlugin` |
| `virtualServerSnapshots` | `Provisioning` only | `virtualServer` | `IVirtualServerSnapshotPlugin` |
| `virtualServerBackups` | `Provisioning` only | `virtualServer` | `IVirtualServerBackupPlugin` |
| `virtualServerFirewall` | `Provisioning` only | `virtualServer` | `IVirtualServerFirewallPlugin` |
| `virtualServerConsole` | `Provisioning` only | `virtualServer` | `IVirtualServerPlugin`, with `CreateConsoleSessionAsync` supported |
| `virtualServerSshKeyRequired` | `Provisioning` only | `virtualServer` | `IVirtualServerPlugin`; the host asks for an SSH public key in the order flow and always sends one to `CreateServerAsync`. A server with no root password answers `SshKeyOnly` |
| `virtualServerPowerOff` | `Provisioning` only | `virtualServer` | `IVirtualServerPowerOffPlugin`; `StopServerAsync` becomes the graceful shutdown and `PowerOffServerAsync` the hard power off |
| `virtualServerScheduledTerminate` | `Provisioning` only | `virtualServer` | `IVirtualServerScheduledTerminatePlugin`; the host calls `TerminateOrScheduleServerAsync` instead of `TerminateServerAsync` |
| `registrarOperations` | `Registrar` only | | `IRegistrarOperationsPlugin` |
| `registrarEmailForwarding`, `registrarDnsManagement`, `registrarWhois`, `registrarChildNameservers`, `registrarDnssec`, `registrarRestore`, `registrarDomainList`, `registrarSuggestions`, `registrarBalance` | `Registrar` only | | the matching interface, for example `IRegistrarWhoisPlugin` for `registrarWhois` |

Declaring a hosting panel, virtual server, registrar or `tax` capability makes the plugin load and shows the capability on the
plugins page. The host calls the hosting panel contracts (see [Hosting panel plugins](#hosting-panel-plugins)) and the registrar
contracts (see "Registrar plugins" below); it does not call the virtual server and `tax` contracts yet: a feature starts to use
one when it ships, and a plugin that declares one before then is loaded but never asked.

A registrar plugin whose registry needs more than the standard contact declares it in the `domainFields` block of its manifest (manifest version 2): each set names the `zones` it applies to, the registrant `holder` (`any`, `individual` or `organization`), the `operations` (`register`, `transfer`, `contactChange`) and the `fields` to ask, each with a key, a label, a type (`text`, `textarea`, `select`, `date`, `number`, `url`), whether it is required and optional length, pattern and options. The host draws the fields at checkout, on the transfer order and in the contact forms, checks the values with the SDK's `PluginDomainFieldRules` before an order is placed or the registrar is called, keeps them encrypted, and passes them to your plugin unchanged as the `ExtendedAttributes` of the register, transfer and contact contexts. The host knows nothing about any zone: what is asked, for which zones, comes only from your manifest.

An `App` plugin answers routes and shows pages, menus and slots without declaring anything. Any other type that declares
`api` routes or `ui` menus, pages or slots must declare `endpoints`, or the package is refused at install and skipped at
startup (`PLUGIN_ENDPOINTS_NOT_DECLARED`). This is how one plugin, for example a `Fulfilment` plugin that sells credits,
also gives the client a screen. An unknown name, a name declared twice, a capability on a type that may not carry it
(`storedCredentials` on anything but `Payment`, `virtualServer` on a `Registrar`) or a capability declared without the one it
needs (`virtualServerSnapshots` without `virtualServer`) is refused the same way (`PLUGIN_CAPABILITY_NOT_ALLOWED`).

A manifest that declares `serverSettings` without `provisioningPanel` or `virtualServer` is refused with `PLUGIN_MANIFEST_SERVER_SETTINGS_NOT_ALLOWED`, and a malformed or repeated server setting key, or one that names a `connectionRole`, with `PLUGIN_MANIFEST_SERVER_SETTING_KEY_INVALID`.

A declared capability is checked against the class when the plugin is activated. If the class does not implement the
interface a capability promises, the plugin is not activated for anything, its own type's calls included: a payment
plugin that declares `storedCredentials` without implementing `IStoredCredentialPlugin` takes no payments, and a
fulfilment plugin that declares `endpoints` without implementing `IPluginEndpoints` receives no fulfilment calls. The
admin log names the plugin and the capability.

### Registrar plugins

A registrar is the plugin whose id a TLD or a domain names: the admin picks it from the installed registrar plugins, and the
host stores the id. A stored id is matched to a plugin id without regard to letter case. The host calls a registrar plugin
only when it declares `registrarOperations`, and builds the connection it passes from the plugin's saved settings by their
`connectionRole` (see below), so the host knows no setting key of yours. A plugin that is not switched on, lacks a required
setting or is mid data migration is treated as not configured, and its domains answer `REGISTRAR_NOT_CONFIGURED`.

What each capability turns on in the screens:

| Capability | What the host does with it |
|---|---|
| `registrarOperations` | availability, register, transfer, renew, the active check, nameservers, contact, lock, privacy, auto renew, EPP code, outgoing transfer, DNS records, TLD prices and Test Connection |
| `registrarDnsManagement` | the DNS management switch and the DNS records section of a domain |
| `registrarEmailForwarding` | the email forwarding switch and its rules |
| `registrarWhois` | the WHOIS lookup |

The other registrar capabilities (balance, child nameservers, DNSSEC, restore, domain list, suggestions) are accepted and shown
but nothing in the host calls them yet. An action whose capability a plugin does not declare is hidden in the admin panel and
the portal, and answers `REGISTRAR_OPERATION_UNSUPPORTED` if it is asked for anyway.

A refusal reason becomes one code and one sentence in the user's language, and your own text is never shown:

| Reason | Code |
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

An order the plugin accepted but has not finished is returned with `Pending` or `RequiresPolling`, and the host asks again
through `CheckDomainActiveAsync`. A renewal carries `CurrentExpiresAt`, the expiry the host held, so a renewal that already
took effect is answered `AlreadyApplied` instead of charging twice. A throw means the outcome is unknown and is never read as
a refusal. A name with a premium price is reported as not available, because the host sells at the TLD's price.

### Server modules

A `Provisioning` plugin that declares `provisioningPanel`, `virtualServer` or `virtualServerList` lists the server modules it
serves in `serverModules`, for example `"serverModules": ["example-panel"]`: the short names an administrator picks for a
server's control panel type, and the host sends the servers of those modules to the plugin. Each id is 1 to 50 ASCII letters,
digits, dashes, dots or underscores, ids repeat nothing (case is ignored) and the list holds at least one. A plugin that
declares none of those capabilities lists no module. A list that breaks this is refused at install and at startup with
`PLUGIN_MANIFEST_SERVER_MODULES_INVALID`.

### Hosting panel plugins {#hosting-panel-plugins}

A `Provisioning` plugin that declares `provisioningPanel` and implements `IProvisioningPanelPlugin` is called for every server whose
module it serves. The host reaches it through the same code that drives its own panels, so an order, a service and the server
screens behave the same whoever drives the panel.

| Operation | When the host calls it |
| --- | --- |
| `CreateAccountAsync` | an order or a setup is provisioned |
| `SuspendAccountAsync`, `UnsuspendAccountAsync` | a service is suspended, and when it is active again |
| `TerminateAccountAsync` | a service is terminated |
| `ChangePackageAsync`, `ChangePasswordAsync` | a package or a password is changed, by the client or by staff |
| `CreateSsoLinkAsync` | the control panel sign in link behind **Open panel**. The host judges the link itself, so a plugin need not repeat the check: it is opened only as an `https` address with no user info on the server's own host name or the host its API is dialled at, otherwise `SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED`. A panel that has no such link answers `NotSupported`; the button then falls back to `GetLoginDetailsAsync` when `provisioningPanelLogin` is declared |
| `ListAccountsAsync`, `GetUsageAsync` | the disk usage report: the accounts page by page, then each account's usage |
| `TestConnectionAsync` | Test Connection on a server and the periodic account count sync |
| `GetLoginDetailsAsync` | the account's login details, only when `provisioningPanelLogin` is declared; without it the host answers that the action is not supported. **Open panel** shows them (sign in page, user name, domain, server address, never the password) when `CreateSsoLinkAsync` answers `NotSupported`. The sign in page must be an absolute `http` or `https` address without user info, otherwise the host answers `SERVICE_CREDENTIALS_UPSTREAM_FAILED` |
| `GetAccountAsync` | the service's panel sync and the read after an account is created: one account by its reference, only when `provisioningPanelAccount` is declared; without it the host answers that the action is not supported |
| `ListPackagesAsync` | the **Change package** dialog of a service, only when `provisioningPanelPackages` is declared: the names of the packages the panel offers, shown as a list to choose from. A plugin without the capability makes the host answer `PANEL_OPERATION_NOT_SUPPORTED`, and the dialog keeps the field where the name is typed in |

**Reading one account.** A plugin that also implements `IProvisioningPanelAccountPlugin` and declares `provisioningPanelAccount` lets the host read one account by its `ProvisioningRef`: its status, domain, package and, when the panel says it, `IpAddress` (an IPv4 or IPv6 address in text form; anything else is ignored). A field the panel leaves `null` is shown as not reported. The host reads the account right after it creates one, to record the IP address on the service, and when staff press **Sync with panel** on a service. The read never changes the panel. A sync takes the platform as the source of truth: through the operations above it asks the panel to suspend or unsuspend the account to match the service and to change the package to the product's package, sets the stored password only when staff tick the box, and records the IP address the panel reports. The domain is reported and never changed. Without the capability a sync answers `PANEL_OPERATION_NOT_SUPPORTED`, and after an account is created the failed read is only logged, so provisioning still succeeds.

**Which plugin serves a server.** The server's module id is compared with each plugin's `serverModules` ignoring case, so a server
saved as `DirectAdmin` is served by a plugin that declares `directadmin`. Nothing stored is rewritten: the service keeps its server and its
`ProvisioningRef`, and the credentials the server already holds reach the plugin in the `PanelServerConnection`. One plugin serves
one module: when two installed plugins declare it, every call is refused with `PANEL_PLUGIN_CONFLICT`. A plugin that is installed
but switched off, not configured, waiting for its data migration or missing a capability it declares answers
`PANEL_PLUGIN_UNAVAILABLE`, and the host never falls back to another provider. Install and switch on the plugin before you upgrade a
deployment whose servers were driven by a panel that has become a plugin.

**What an answer does.** Each operation answers a `PanelOperationOutcome`:

| Outcome | In the host |
| --- | --- |
| `Succeeded`, `AlreadyApplied` | The operation is done. A repeat of a done operation is success, so a retry is safe. |
| `Pending` | The panel accepted the work and finishes it itself. For every operation except create the host counts it as done and notes it in the log. For create the service stays pending and the caller is told `PROVISIONING_PENDING` to try again; answer `AlreadyApplied` for that user name once the account is ready, and the next attempt adopts it. |
| `NotFound` | The panel has no such account: `PANEL_ACCOUNT_NOT_FOUND`. Terminating an account that is already gone counts as done. |
| `NotSupported` | `PANEL_OPERATION_NOT_SUPPORTED`. |
| `Refused` | The code of the `PanelRefusalReason`: `PackageUnknown` is `PANEL_PACKAGE_UNKNOWN`, `UsernameInvalid` is `PANEL_USERNAME_INVALID`, `DomainInvalid` is `PANEL_DOMAIN_INVALID`, `PasswordRejected` is `PANEL_PASSWORD_REJECTED`, `LimitReached` is `PANEL_LIMIT_REACHED`, `AccessDenied` is `PANEL_ACCESS_DENIED` and every other reason is `PANEL_REFUSED`. The reader sees the sentence of that code in their own language, never the plugin's text. |

A plugin that throws is logged by plugin id, operation and exception type only, never the message, and answers a generic upstream
failure. A create that throws leaves the outcome unknown (`PROVISIONING_OUTCOME_UNKNOWN`), and the retry adopts the account if it
exists, so create must be idempotent by user name and answer `AlreadyApplied` for an account that already exists;
`ProvisioningContract.AssertCreateIsIdempotentAsync` checks it.

**The connection.** The plugin receives the server as the host stores it: host name, address, `UseSsl`, user name, access hash, API
token and `Password`, with `Port` null because the host keeps no panel port. The secrets print as `***` in a log line or an exception, and
the plugin logs none of them. The stored password is read for a plugin call only; no provider built into the host receives it.

### Virtual server plugins {#virtual-server-plugins}

A `Provisioning` plugin that declares `virtualServer` and implements `IVirtualServerPlugin` is called for every server whose module it
serves, through the same provisioning code as a hosting panel: a virtual server is a service on a server the host knows. Which kind of
plugin drives a service is decided in one place, from the capability of the plugin that serves the server's module, never from the
module's name. A module that a hosting panel plugin also serves stays with the panel plugin.

| Operation | When the host calls it |
| --- | --- |
| `CreateServerAsync` | an order is provisioned. The service's domain is the server's name and host name (it is stored before the first call, so a retry sends the same name and the plugin answers `AlreadyApplied` with the same reference), the product's package name is the plan and the service's password is the root password. The product names no image yet, so the image id is empty. |
| `SuspendServerAsync`, `UnsuspendServerAsync` | staff or the billing cycle suspend or unsuspend the service. |
| `TerminateServerAsync` | the service is terminated. A server the platform no longer has counts as done. |
| `TerminateOrScheduleServerAsync` (`IVirtualServerScheduledTerminatePlugin`, declared as `virtualServerScheduledTerminate`) | the service is terminated, instead of `TerminateServerAsync`, for a platform that removes a server only at a later date (for example at the end of the paid term). The plugin answers `VirtualServerTermination.RemovalScheduledAt`, the host terminates the service, stores the date and never sends the terminate again; a repeat answers `AlreadyApplied` with the same date. |
| `ChangePlanAsync` | **Change package** on the service. |
| `TestServerConnectionAsync` | **Test connection** on the server in the admin panel. |
| `StartServerAsync`, `StopServerAsync`, `RebootServerAsync` | the client runs **Start**, **Stop** or **Restart** on the **Server controls** card of an Active service. |
| `PowerOffServerAsync` (`IVirtualServerPowerOffPlugin`, declared as `virtualServerPowerOff`) | staff press **Force power off**, or the client does when the product allows it (`allowClientForcePowerOff`). The button is shown only when the plugin declares the capability. Idempotent like stop. |
| `RebuildServerAsync` | the client rebuilds the server. The host first reads `ListImagesAsync` and refuses an image id the list does not hold (`PANEL_IMAGE_UNKNOWN`) before it calls the plugin. It sends a root password the host generated. It also sends the service's SSH public key in `SshPublicKey`, since a rebuild erases the keys of the earlier install; for a plugin that declares `virtualServerSshKeyRequired` it is never `null`, and a service without a key is refused with `PRODUCT_SSH_KEY_REQUIRED` before the plugin is called. |
| `ResetRootPasswordAsync` | the client asks for a new root password; the host sends one it generated. |
| `CreateConsoleSessionAsync` | the client opens the console. Called only when the plugin declares `virtualServerConsole`. The console is an address (`Url`) or, in the structured form, an endpoint (`VirtualServerConsole.FromEndpoint`: `Protocol` `Vnc`, `Serial` or `Web`, `Host`, `Port` and a secret `Password`) the client opens with their own client; the host checks it, answers it once and never logs the password. A plugin that answers the endpoint form sets `minHostVersion` to the first host release that shows it. |
| `GetServerUsageAsync` | the card reads the server's state and use. |
| `ListImagesAsync` | the card lists the images a rebuild may use, and the product form lists the images a server can be created and rebuilt from. |
| `ListPlansAsync` | the product form lists the plans a product can be sized by; the plan chosen is stored as the product's package and sent as the plan of the create. A plan may carry a `DisplayName` when the platform's plan names are not unique and `Name` holds the plan id: the form shows `DisplayName ?? Name` and the host still stores and sends `Name`. |
| `ListServersAsync` (`IVirtualServerListPlugin`, declared as `virtualServerList`) | **Platform servers** on the server list pages through the platform's servers by the cursor, to compare them with the host's services. A plugin that does not declare it answers `PANEL_OPERATION_NOT_SUPPORTED`. |

The answers are the ones of a hosting panel: `Succeeded`, `AlreadyApplied` and `Pending` are done, `NotFound` is `PANEL_ACCOUNT_NOT_FOUND`,
`NotSupported` is `PANEL_OPERATION_NOT_SUPPORTED` and a refusal answers the code of its `PanelRefusalReason`. A plugin that cannot set
the root password it was sent and generates one answers it in `VirtualServerInstance.GeneratedPassword`, and the host stores it on the
service. A plugin that throws is logged by plugin id, operation and exception type only, and a create that throws leaves the service
pending with `PROVISIONING_OUTCOME_UNKNOWN`, so the retry adopts the server by its name. A root password the platform generated (`VirtualServerRootPassword.GeneratedPassword`) is the one the client is shown, and otherwise the
one the host sent. The host answers it once with `Cache-Control: no-store` and never stores, logs or audits it. A console address is a
credential too: the host hands it on only when it is an absolute `https` address without user info and `ExpiresAt` is set, is in the
future and is at most one hour away (a platform that does not say when the address expires is refused, with `SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED`),
and it is never logged. The address may be on any host, because platforms serve consoles from hosts of their own, so keep the lifetime
short. A usage figure that is negative or not a number is dropped, and a processor use above 100 is shown as 100. The plan list and the
server listing are admin reads: the listing is followed to its last page (at most 1000 pages) and nothing is changed from it.

**SSH key only.** A platform that gives root no password answers `VirtualServerInstance.SshKeyOnly` on the create, with neither `GeneratedPassword` nor `PasswordUnknown`. The host marks the service SSH-key-only, stores no password, shows "SSH key access only" instead of one and offers no root password reset (`SERVICE_SSH_KEY_ONLY`). A plugin whose platform cannot create a server without a key declares `virtualServerSshKeyRequired`: the order, a trial and the admin create then ask for an ED25519 public key, refuse a missing or invalid one (`PRODUCT_SSH_KEY_REQUIRED`, `PRODUCT_SSH_KEY_INVALID`) and always send one in `VirtualServerCreateContext.SshPublicKey`; the plugin refuses a create without a key with `PanelRefusalReason.Other`. `VirtualServerContract.AssertSshKeyOnlyIsReportedAsync` checks the answer.

### SSH agent profile of a hosting panel plugin {#ssh-agent-profile}

A server of a panel plugin can have its SSH keys managed through the SSH key agent the host keeps (see [SSH key agent](../servers/ssh-key-agent.md)). The agent needs a profile that tells it how to recognise the panel's accounts, and a plugin ships its own, so the host names no panel. A plugin that declares `provisioningPanel` sets `sshAgentProfile` in the manifest and carries the files in its package:

| Package path | Holds |
| --- | --- |
| `agent/profile.conf` | The profile, one file in the agent's own configuration format (one `[agent]` section). At most 8 KiB. `provider` must equal `sshAgentProfile` and `binding` must be empty, because the host sets it for each server. It may set only keys the agent defines, and `helper_dir` and `account_check_command` must stay inside `/usr/local/libexec/hostpanel-ssh-key-agent`. |
| `agent/helpers/<name>` | The small programs the agent runs for the profile, one file each directly in the folder, installed under the helper folder of the profile. At most 32 files of 64 KiB each. A name is a letter or a digit followed by letters, digits, dots, underscores or hyphens. |

The files are covered by the package signature like the rest of the package, and the host checks them with the `Hostpanel.Sdk.Packaging` package, the same code you run before you publish (`PluginAgentPackageChecker`). A profile that breaks a rule is refused at install (`PLUGIN_MANIFEST_SSH_AGENT_PROFILE_INVALID`, `PLUGIN_MANIFEST_SSH_AGENT_PROFILE_NOT_ALLOWED`, `PLUGIN_SSH_AGENT_PROFILE_MISSING`, `PLUGIN_SSH_AGENT_PROFILE_FILE_INVALID` and `PLUGIN_SSH_AGENT_HELPER_INVALID`). A plugin that was installed before a rule existed stays loaded and its servers simply have no profile to install, with one warning in the log.

For a server whose module the plugin serves, the host offers the profile on the server's SSH dialog and builds an installer bundle for it: the agent and its files plus the plugin's profile and helpers, packed the same way every time, so the SHA256 the administrator sees is the one of the download (`GET /api/public/ssh-agent/bundle.tar.gz?profile=<id>`, answered 404 `SSH_AGENT_PROFILE_NOT_FOUND` for an id no loaded plugin ships). A file of the plugin replaces a file the host embeds at the same path. Two plugins that ship the same profile id are not allowed: the second one loads without its profile.

### Registrar connection roles

A `Registrar` plugin may mark which member of the registrar connection a setting fills with `connectionRole` on that setting:
`accountName`, `apiKey` (a `secret` setting), `apiUrl` (a `url` setting), `clientIp` or `testMode` (a `boolean` setting). A role is
given to one setting only, and a plugin that gives any role gives both `accountName` and `apiKey`. A manifest that breaks this
is refused with `PLUGIN_MANIFEST_CONNECTION_ROLE_NOT_REGISTRAR`, `PLUGIN_MANIFEST_CONNECTION_ROLE_DUPLICATE`,
`PLUGIN_MANIFEST_CONNECTION_ROLE_TYPE_MISMATCH` or `PLUGIN_MANIFEST_CONNECTION_ROLES_INCOMPLETE`. These are the checks of the
packaging package, so running the package on your plugin before you publish finds them first.

### The panel transport

A hosting panel, virtual server or registrar plugin takes `IPanelTransport` in its constructor and builds every request on the
client it gives, and never creates its own `HttpClient`. The host's client refuses loopback, link-local and cloud metadata
addresses, follows no redirect (a 3xx answer reaches the plugin as it is), never repeats a request and gives up after 120
seconds. `CreateClient(server)` is the one to ask for when the plugin talks to a server it has a `PanelServerConnection` for: if
the operator ticked "Trust the self signed certificate of this server" on the server form, that client accepts the certificate
of that server's host name and of nothing else. The setting is the operator's alone and off by default; the plugin has no
switch of its own. The host keeps no panel port, so `PanelServerConnection.Port` is `null` and the plugin uses its own default.
`PanelServerConnection` also carries `UseSsl` and `Password` as the server stores them. The plugin owns the `HttpClient` it is given and disposes it when it is done (`using var http = transport.CreateClient(server);`).

Each entry in `fields`:

<SettingTable :settings="[
  { name: 'key', type: 'string', default: '', description: 'Setting key read with GetConfig(key).' },
  { name: 'label', type: 'string', default: '', description: 'Label shown next to the field on the integration page.' },
  { name: 'type', type: 'string', default: 'text', description: 'Field type: text, secret, select or textarea.' },
  { name: 'required', type: 'boolean', default: 'false', description: 'When true, the integration page shows Not configured until this field is filled.' }
]" />

## Websites and databases on a client's hosting {#hosting-access}

A plugin that deploys something to a client's hosting (a site builder, a store, a deploy tool) can ask the host to set up the
website and the database it needs, instead of asking the client to do it by hand. This needs SDK 3.9.0 or later. Declare what
you need in the manifest, and read it at run time through `IPluginHostHostingApi`, which extends `IPluginHostApi` without
changing it:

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

| Member | Needs | What it does |
|--------|-------|--------------|
| `GetHostingCapabilitiesAsync` | any of `ssh`, `websites`, `databases` | Tells which of the three the service supports, and the PHP versions of its server. A kind the manifest does not declare reads as false. |
| `EnsureWebsiteAsync` | `websites` | Makes sure the website exists as the specification says. Asking again with the same specification answers the stored website without calling the server; with another one, the server and the record are updated. The answer's `PhpCliPath` (SDK 3.16.0) is the absolute path of the PHP command line binary of the website's PHP version, so a deploy can run the same PHP as the site; it is null when the website has no PHP or the server did not report the path. A website stored before the host kept the path is set up once more on its next call to learn it. |
| `RemoveWebsiteAsync` | `websites` | Removes a website this plugin set up. Removing twice is fine. |
| `EnsureDatabaseAsync` | `databases` | Makes sure a database exists for the label. The password is in the answer to the call that created it and nowhere else: a repeat answers the same database with a null password. |
| `RemoveDatabaseAsync` | `databases` | Drops a database this plugin created. Removing twice is fine. |

The rules the host applies, in this order, and a refusal at any step is a `PluginHostAccessException` whose `Failure` says why:

1. The call is a client-area call, the caller holds the right to manage the account's access (the same right the client portal asks for SSH keys), and the manifest declares the kind. Otherwise `NotAllowed`.
2. The service is the call's client's. A missing service and another client's answer the same `NotFound`.
3. An administrator bound the service's product to one of your slot widgets. Otherwise `NotAllowed`. Removing never needs the binding.
4. The request is valid: the host name is the service's own domain or a subdomain of it, in lower case; the document root is a relative path of one to six plain segments inside the account's home (no leading dot, at most 200 characters); the PHP version is written like `8.3`; `DocumentRootMayBeLink` needs a PHP version; a database label is a lower case letter followed by up to fourteen lower case letters or digits. Otherwise `InvalidRequest`.
5. The service has a hosting account on a server that can set sites up. Otherwise `Unavailable`.
6. The host name or label is not another plugin's (`Conflict`), and the service holds fewer than 25 websites and 25 databases (`LimitReached`).
7. The plugin's hosting budget for the client is not spent (`RateLimit:HostingResources`, 10 a minute by default). A spent budget answers `ServerUnavailable`; the host never goes ahead when it cannot count.
8. The plugin is still switched on. A plugin switched off during the call gets `NotAllowed` and what it just set up is taken back.

A website or database is always set up on the service's own server and account; nothing a plugin sends can name another one.
What the plugin sets up belongs to that plugin: another plugin cannot remove it through this API.
When the service is terminated the host marks its websites and databases as removed without calling the server, because the
hosting account is gone. The database user can connect from the server itself only (`127.0.0.1`, port `3306`), so a plugin
that deploys over SSH uses it from the deploy. Store the password where you keep your own secrets and never log it: the host
prints it as `***`, keeps no copy, and a lost password means removing the database and creating it again.

## The server connection of a client's service {#service-connection}

A plugin that talks to the panel behind a client's service (a backup tab, a usage page, a one click tool on the service
page) needs to know which server the service runs on and which account the panel holds for it. This needs SDK 3.11.0 or later.
Declare the access in the manifest, and read it at run time through `IPluginHostServiceConnectionApi`, which extends
`IPluginHostApi` without changing it:

```json
"hostAccess": ["serviceConnection"]
```

```csharp
if (host is IPluginHostServiceConnectionApi connections)
{
    PanelAccountContext account = await connections.ResolveServiceConnectionAsync(serviceId, ct);
    // account.Server is the server and its stored credentials, account.Service.ProvisioningRef is the account name.
}
```

The rules the host applies, in this order. A refusal at any step is a `PluginHostAccessException` whose `Failure` says why:

1. The call is a client-area call, the caller holds the right to see passwords on the account (the same right the client portal asks), and the manifest declares `serviceConnection`. Otherwise `NotAllowed`. An administrator call has no client and gets nothing.
2. The service is the call's client's. A missing service and another client's answer the same `NotFound`.
3. An administrator bound the service's product to one of your slot widgets. Otherwise `NotAllowed`. The `productIds` in your own manifest never count.
4. The service is active, has a provisioning reference and is assigned to a server that still exists. Otherwise `Unavailable`.
5. The plugin is still switched on. Otherwise `NotAllowed`.

Every grant is written to the client's activity log as "Plugin {id} read the server connection of service #{n}", with the
plugin and the service only, and the line is saved before the answer is handed over. A refusal writes no line.

The answer carries the credentials the host stores for the server (the password, the API token and the access hash, each only when saved).
They are for your own panel and nothing else: send them only there, never log them, put them in a route reply or keep them past the call.
The host prints them as `***` in every message it writes. Because the host keeps no panel port, `Port` is `null` and your plugin uses its own
default, and `AccountId` is `null` until the server form stores one.

A service tab is declared like any other slot widget. The tab asks the route, and the route resolves the connection with the service id from its path:

```json
"ui": { "slots": [ { "slot": "client.service.tabs", "id": "backups", "title": "Backups", "contextKeys": ["serviceId"], "view": "views/backups.json" } ] },
"api": { "client": [ { "method": "get", "path": "/backups/{serviceId}", "permission": "ViewProductsServices" } ] }
```

## Selling your own products {#sales}

A plugin can sell one-off products, such as packs of credits, through the host's checkout and invoices. It needs SDK 3.24.0 or later, host 0.23.0 or later, the `sales` kind in `hostAccess`, and, to be told that an offer was paid, the `fulfilment` capability (or the `Fulfilment` type) with `IFulfilmentPlugin`.

```json
"manifestVersion": 2,
"capabilities": ["endpoints", "fulfilment"],
"hostAccess": ["sales"],
"minHostVersion": "0.23.0"
```

```csharp
if (call.Host is not IPluginHostSalesApi sales)
{
    return; // the host is older
}

// On an admin-area call: create or update an offer.
var offer = await sales.SaveOfferAsync(
    new PluginOfferSpec("pack-500", "500 credits", null, 9.99m, Metadata: """{"credits":500}"""), ct);

// On a client-area call: what this client can buy, each with its CheckoutPath.
var offers = await sales.ListOffersAsync(ct);
```

- A saved offer is an ordinary catalogue product of the digital type with the SKU `{pluginId}:{key}`, in a product group named after the plugin. It is bought once: its service has no renewal date and no recurring amount, nothing is provisioned on a server, and the storefront's product family pages do not list it. Send the client to `CheckoutPath`, which leads to the normal checkout.
- The host stores SKUs in upper case. Compare `FulfilmentLine.Sku` with your SKU ignoring case, or match on `ProductId`. The line's `BillingCycle` is `null`, and its `Metadata` is what you had saved when the order was placed; a later save does not change it.
- `PluginOffer.Metadata` returns what you saved, as it is now, in the admin-area and the client-area lists, so you need not keep a copy of your own. Compare it as JSON, not as text. Keep nothing secret in it: every fulfilment plugin told about an invoice sees the metadata of its lines.
- `Price` is in the installation's base currency, above zero, with no more decimals than that currency has. It is converted to the other enabled currencies when the offer is saved, so save it again after exchange rates change. A client is offered it in the currency they pay in.
- Only admin-area calls write. A client-area call lists only what that client can buy, and only for a caller who may place orders.
- A plugin reaches only the offers it saved. `Key` is lower-case letters and digits joined by `-`, `_` or `.`, at most 32 characters; the key and the plugin id together must fit the 64 characters of a SKU.
- `RemoveOfferAsync` retires the product and never deletes it, so past orders and invoices keep it. Saving the same key again brings it back.
- While your plugin cannot be told about payments (disabled, not configured, awaiting a data migration or uninstalled), your offers are left out of the catalogue and cannot be ordered (`PRODUCT_OFFER_UNAVAILABLE`, 409). An offer paid before that is delivered once the plugin is back. An offer is bought through the checkout only.
- The offer needs a plugin that takes fulfilment: without the `fulfilment` capability (or the `Fulfilment` type) `SaveOfferAsync` is refused with `NotAllowed` and no offer is listed to a client.
- While your plugin is installed but cannot be asked, an invoice with your offer cannot be refunded (`REFUND_ADVICE_UNAVAILABLE`); once it is uninstalled it can. Such an invoice takes no account credit note (`CREDIT_NOTE_OFFER_REFUND_ONLY`). If the whole invoice is refunded before you were ever told it was paid, you are told neither.
- One invoice can hold your offer beside other lines, such as a domain or hosting from the same cart. `OnInvoiceRefundedAsync` is called again for every further refund of the invoice: `RefundedAmount` is everything refunded so far, and `InvoiceTotal` (SDK 3.24.0) is the most that can be, tax and the other lines included. `AccountCredit` is the account credit that paid a part of the invoice; the total is without it, so measure a refund against the two together. `RefundAdviceContext` carries `InvoiceTotal`, `AccountCredit`, `AmountRefunded` and `TaxRate`.
- The service of an offer is not hosting. Its pages offer no usage, password, SSH, plan change or cancellation, and a widget of `client.service.tabs` or `admin.service.panels` shows on it only when the operator or your manifest's `productIds` binds the widget to that product.
- A refusal is a `PluginHostAccessException`: `NotAllowed`, `InvalidRequest`, `Conflict` (another product holds the SKU), `LimitReached` (100 offers, or the installation's product cap), `NotFound` or `Unavailable`.

## Product names {#product-names}

A plugin that shows products, for example the product of each service `ListServicesAsync` answers or the products an
admin page is set up with, can read their names through `IPluginHostCatalogApi`, which extends `IPluginHostApi` without
changing it. This needs SDK 3.18.0 or later and no `hostAccess` kind. Show the id when the host is older and lacks it:

```csharp
if (call.Host is IPluginHostCatalogApi catalog)
{
    IReadOnlyList<PluginProduct> products = await catalog.GetProductsAsync(productIds, ct);
    // products holds an id and a name for each product the caller may see, ordered by id.
}
```

One call takes at most 50 distinct ids (`IPluginHostCatalogApi.MaxProductIds`); more is an `ArgumentException`. A repeated
id counts once, and an id that is not positive, does not exist or may not be seen is left out of the answer. Products have
one name, answered as stored.

What a call may read depends on the panel it came through, which the host decides:

- An admin-area call, with or without a client, reads every product, hidden ones and ones in a hidden group included.
- A client-area call reads only what that caller could see in the portal: an offered product (active, in an active group),
  or the product of one of the client's services when the caller holds View Products & Services. A hidden product is
  left out as if it did not exist, so a client page never learns of it.

## Layout of blocks

The panel lays blocks out by kind, with nothing to set in the view. Consecutive `stat` blocks form one grid of tiles, and a `stat` with `format: "badge"` shows its value as a badge. Consecutive `link` blocks form one wrapping row of outline buttons; a link that leaves the panel carries an external-link mark. A `header` block is the page title on a plugin page and a compact section title when the view is shown inside a widget on a host page. The tab bar of a `tabs` block scrolls sideways when the tabs do not fit. On a client page with the workspace layout, a `compact` header keeps its primary action in the bar and puts two or more other actions behind one "..." button; the `actions` of a `tabs` block stand in such a menu too. Give every action a label that makes sense on its own.

A badge `stat` that reads a `source` can colour its badge by the reply with `toneWhen` (SDK 3.20.0, host 0.12.0): a list of 1 to 20 rules, each exactly `{ "field", "equals", "tone" }`. `field` is a dotted path into the reply of the block's own `source` route (the field shown or any other one), `equals` is one value or a list of values compared exactly as in `visibleWhen`, and `tone` is `neutral`, `info`, `success`, `warning`, `danger` or `primary`. The first rule that holds gives the tone; when none holds the badge stays neutral. The rules read the same reply as the value, so they add no request. A `toneWhen` anywhere else, or on a stat without a `source` or the `badge` format, is refused at install with `PLUGIN_VIEW_CONDITION_INVALID`.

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

## View state

A page or slot view (`{ "schema": 1, "blocks": [...] }`) can react to its own data without a reload. Three optional
members do it; all need SDK 2.2.0 or later, and the view schema stays 1.

**A condition** is one shape, used by `visibleWhen` and by `followUp.until`, with exactly these three members:

```json
{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "site.status", "equals": ["ready", "live"] }
```

- `route` is a `GET` route your manifest declares in the same area as the page or slot.
- `field` is a dotted path into the JSON answer (letters, digits, `_` and `-` per segment, at most 200 characters).
- `equals` is one JSON value (string, number, `true`, `false`, `null`) or a list of 1 to 20 of them. The condition holds
  when the field strictly equals one of them: `"1"` does not match `1`.

**`visibleWhen`** goes on any block, including header actions and blocks inside tabs. The block is shown only when the
condition holds; while it is read, when the read fails, or when the field is missing, it stays hidden. It is read again
when the block's own `id` is refreshed. Hide a create form once a site exists:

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

**How often a route is read.** A page is one picture of your data. Every block, condition and card that names the same
`GET` route on a page is answered by one request, and the panel sends a new one only when the page is refreshed (an
action, a form, a conversation turn or a follow-up asked for it) after any call that is not a read ended, or when a
conversation turn begins or ends. A block that appears later takes the answer the page already holds, so a page naming
one state route in ten places costs one request per refresh, not ten. The panel keeps no read past that moment, none
older than ten seconds and none from another page. A route read by
several blocks is still read once for each refresh, so keep it cheap to answer.

**`confirm`** is a text key, only inside a form's `submit`, and optional. Its text is the question the panel asks before
the form is sent, in the client portal and in the admin; nothing is sent unless the reader agrees. It works like the
`confirm` of an action block, and a host older than this member ignores it and sends the form at once.

**`min`** and **`max`** are numbers on a `number` field, and optional. The step buttons stay inside the range, and a field
whose `min` is not negative takes no typed minus sign. They help the reader; your route still checks the value. A field without
a `placeholder` shows a hint for its type in the client area, and its label in the admin panel. A host older than these members ignores them.

**`resetOnSuccess`** is `true` or `false`, only inside a form's `submit`. After a successful submit every field goes
back to empty.

**`followUp`** goes on an action block or inside a form's `submit`, with exactly `refresh` and `until`. After a
successful call (and its normal `refresh`), the panel reads `until.route` again and again, refreshing the listed blocks
each time, until the condition holds (then once more), it runs out of attempts, or the reader leaves the page. A failed
read counts as an attempt. The watch outlives the button that started it, so a button that hides itself once its work is
done (a `visibleWhen` on the same data) does not stop it. The sentence the action answered with is taken down when the
condition holds, so a line like "is being published" does not outlive the publish. Show a publish result without a
reload:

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

Both examples assume the view also has blocks with the ids `site` and `publish-result`, and that the manifest declares
the three routes in its `api` block and the label keys in `locales.en`:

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

`refresh` lists 1 to 20 block `id`s, each present in the same view. Give every block that has an `id` its own, in any
container (a tab, a pane, a header): the panel treats blocks that share one as one block, so a refresh would reach all of
them and a new follow-up of one would end the running follow-up of the other. A view that gives one `id` to two blocks is
refused at install (`PLUGIN_VIEW_BLOCK_ID_REPEATED`); a plugin that is already installed with such a view still loads, the
host writes a warning in its log, and the panel draws every block but acts on blocks with one `id` as if they were one. The `id` of a tab or of a preview source is a separate name and may match a
block's. How often and how long the panel polls is the
host's choice, not yours: every 3 seconds, at most 20 times (about a minute). A long job should report its own state on
the `until` route rather than expect more time.

**`repeatUntil`** goes on an action block or inside a form's `submit`, with exactly `field` and `equals` (the same rules as
in a condition), and is for work longer than one call may last. The host ends a route call after a limit (30 seconds for a GET and 120 for a change by default), so a long job
does one step per call and answers how far it got. The panel sends the same call, with the same body, again until `field` of
the call's own answer equals `equals`:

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

The button stays busy the whole time and the `message` of each answer is shown as the progress ("Step 2 of 4"). `refresh`,
`followUp`, `resetOnSuccess` and `navigate` run once, at the end. A refusal stops it and shows its sentence, and so does
leaving the page; the panel also stops after 20 calls, with a pause of a second between two. Your route must therefore be
resumable: each call goes on from the step the last one finished, whatever the body, and one more click finishes a job that
was cut short. A host older than this member (before 0.16.1) ignores it and makes one call per click, so keep a way to go on by hand.
`followUp` only watches work that runs by itself; `repeatUntil` is what drives it.

**`bodySource`** goes on an action block in the client area and makes the button send what the reader saw. It holds
exactly a `GET` `route` and 1 to 10 `fields`, each a body member (a camelCase name, not a label member such as `title`)
and the dotted path it is read from. Without it an action posts `{}`, as before.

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

The action needs an `id` and a `POST`, `PUT` or `PATCH` route, and a `labelSource` must read the same route: the panel
makes one read for both, so the button sends the value on its label. The button is disabled until every member has been
read as a string, number or boolean. The body is fixed at the click. A refused call reads the data and the action's
`refresh` blocks again, so answer a conflict with your own sentence; your route, not the panel, decides whether the value
is still current. A result card's action in a chat event carries a literal `body` of the same shape; an event with a
malformed one loses that action.

An action may open an address the route answers with in a new tab: `openUrlFrom` names the field of the JSON reply
that holds an absolute https URL (for example a one-time sign-in link). The panel opens the blank tab on the click, so the
browser allows it, reads the field after the call, and sends the tab there only when the address passes the same check as
a link block (an origin in the page's `externalOrigins`, a `https://*.example.com` pattern admits every subdomain). A
failed call or a refused address closes the tab and shows the usual error. `openUrlFrom` is a name of 1 to 64 letters,
digits or underscores, on an action that calls a route and has no `navigate`; anything else is
`PLUGIN_VIEW_OPEN_URL_INVALID`.

A view that breaks these rules is refused at install and skipped at startup: `PLUGIN_VIEW_ACTION_BODY_INVALID` (a bad
`bodySource`, or one in the wrong place), `PLUGIN_VIEW_CONDITION_INVALID` (a bad
condition, a condition route that is not `GET`, `visibleWhen` outside a block), `PLUGIN_VIEW_FOLLOW_UP_INVALID` (a bad
`followUp` or `repeatUntil`, or one in the wrong place, a `refresh` id no block carries, `resetOnSuccess` that is not a boolean or not in a
`submit`), and `PLUGIN_VIEW_ROUTE_UNDECLARED` for a condition route the manifest does not declare.

Two checks were added after plugins were already installed, so they apply to an **install** only: `PLUGIN_VIEW_BLOCK_ID_REPEATED`
(one `id` on more than one block) and `PLUGIN_VIEW_INVALID` for a mistyped display member (a header's `compact`,
`titleSource` or `subtitleSource`, an action's `labelSource`, a preview's `note`, a table's `display`). A plugin that is
already installed with such a view is not removed by a host upgrade: it loads, and the host writes one warning per fault
to its log. Fix them in your next version, because uploading it will be refused until you do.

## Working screens: layout, split and preview

Needs SDK 3.2.0 or later; the view schema stays 1.

A client page may set `"layout": "workspace"` (`PluginPageLayouts`) in `plugin.json`: full width, no service side menu,
a slim link back to the service (its `{serviceId}` path parameter names which). Absent means `standard`. An admin page
takes no layout. A bad value is `PLUGIN_PAGE_LAYOUT_UNKNOWN`.

`split` puts two panes side by side, stacked on a phone, and never nests inside a split (`PLUGIN_VIEW_SPLIT_INVALID`):

```json
{ "kind": "split", "panes": [ { "blocks": [ { "kind": "chat", "send": { "method": "post", "path": "/chat" } } ] },
                              { "blocks": [ { "kind": "preview", "sources": [ ] } ] } ] }
```

`preview` shows one address in a sandboxed frame, on a client page only:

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

Up to 5 `sources`, each exactly `id`, `label`, a `GET` `route` and a dotted `field`; `size` is `desktop` or `phone`, and
the reader can switch both. A bad shape, or a preview in a slot or on an admin page, is `PLUGIN_VIEW_PREVIEW_INVALID`.

The query parameter `hp-revision` is reserved for the panel: when it draws a preview again it adds `hp-revision` to the address, so the browser cannot answer with a cached page. A page of yours must not use that name for its own purposes.

**Letting the reader select elements.** A preview may declare `selection`, and a chat in the same document `"selection": true`; both are off when absent:

```json
"selection": {
  "sources": ["preview"],
  "route": { "method": "post", "path": "/services/{serviceId}/site/selection" },
  "release": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "previewRelease" }
}
```

`sources` are the source ids that may select: leave a live site out. The framed page runs your own script and talks to the panel with `postMessage`, `{ "type": "hostpanel.preview.selection", "version": 1, "release": "...", "event": "ready" | "toggle" | "exit", "id": "..." }`, and receives `{ type, version, "event": "state", "active": bool, "selected": [ids] }` from the panel. The select button appears only after `ready`. `id` is a dotted path of letters and digits, at most 128 characters and 20 per selection. **A message is a claim, never trusted:** the panel accepts it only from its own frame's window, in exactly this shape, naming the release your route reports, on a listed source, and a `toggle` only while the mode is on; any script in the frame could still send one. So your `route` gets `{ "releaseId", "ids" }` and answers `{ "items": [{ "id", "label" }] }` with the ids it really knows, and the panel draws only those labels. The next chat message carries `"selection": { "releaseId", "ids" }`, which your server must check again; take no text from the frame. A chat that takes a selection may also carry `selectionActions` (`[{ "label", "text"? }]`): buttons shown while something is selected, each of which writes its `text`, or its `label` without one, at the beginning of the message for the reader to finish and send. Treat `ids` and `releaseId` as untrusted input in both routes: they come from page script, whatever the panel checked first, so validate them against your own data and never use one as a path, a query fragment or text for a model without that check. A selection is emptied when the release changes. The panel then ignores the frame until it says `ready` again, so **the framed page must send `ready` again after a release change** (a new document does so by loading; a page that updates itself in place must send it itself), or the select button stays hidden. A "try again" (`resend`) sends the same selection while its release is on the preview; once the release has changed the panel sends nothing, tells the reader the page changed and to select again, and leaves the text in the message field, because the message without its selection would reach further than what the reader chose. The panel only reads the release when it reads the block, so **your chat route must refuse a `releaseId` that is no longer on the preview, with a problem reply and before it changes anything**: the panel's check is a courtesy, and yours is the one that holds. One preview per document may declare `selection`, since the claim does not say which preview made it. A bad shape, a second selecting preview, or a chat selection with no preview selection, is `PLUGIN_VIEW_SELECTION_INVALID`.

**Links to the reader's own sites.** A plugin is published once and runs on every installation, so it cannot list the
domains of each. A link block (and a link in a chat card) may also point at the `https` origin of a domain of the reader's
own active hosting services, under the same rule as a preview below: only on a product the operator bound to your plugin's
slot widgets, as the domain was typed at order (with its `www` name), only for a reader who may see services, never the
panel's own origin. The same list reaches a slot widget's view. So an "open live site" or "open stage preview" link needs
no `externalOrigins` entry for sites hosted on the installation; list an origin only for an address outside it. The
admin panel has no reader account, so there only the manifest's origins apply. Your plugin cannot change any of this.

**What may be framed.** The address the route returns is shown only when its origin is one of your manifest's
`externalOrigins` (a pure `https` origin) or a domain of the reader's own active hosting services on a product the
operator bound to your plugin's slot widgets, as the service's domain was typed at order (with its `www` name, and only for
a reader who may see services; your manifest's `productIds` do not count, nothing bound means no domains, and the panel's
own origin is never on the list). Anything else shows nothing, with no message, and your plugin cannot
change that: the host writes the list per reader, and the same list narrows the page's `frame-src`, so a browser refuses
any other frame too.

**A private preview on its own host name.** A plugin that serves a preview under a fixed name below the site's domain,
such as `preview.example.com` for a site on `example.com`, declares that label in its manifest:
`"frameSubdomains": ["preview"]` (needs SDK 3.21.0 or later and host 0.13.0 or later). The host then also allows
`https://preview.<domain>` for each domain on the list above, and only for those: the label is joined to the reader's own
bound service domains, never to a domain your plugin names (a stored `www.` is dropped first). Each entry is one DNS label,
1 to 63 lowercase letters, digits and inner hyphens with no dot and no wildcard, at most 10, none repeated; anything else is
refused at install with `PLUGIN_MANIFEST_FRAME_SUBDOMAINS_INVALID`. These origins are link origins as well. An older host
ignores the member, so set `minHostVersion` when your preview depends on it.

**Under a shared zone the named host is a sibling.** An operator who hands out one label per service under a zone with a
wildcard DNS record and certificate (`shop.sites.example.net` under `*.sites.example.net`) lists that zone in System
Settings → Hosting → Shared zones. `stage.shop.sites.example.net` would be two levels deep, which the wildcard does not
cover, so for such a domain the host frames the sibling `https://shop-stage.sites.example.net` as well and accepts it as a
website of the service. Do not build the name yourself: read `PluginHostingCapabilities.SharedZones` and call
`PluginCompanionHostnames.For(domain, "stage", zones)` (SDK 3.22.0, host 0.15.0), which gives `stage.<domain>` everywhere
else, the same name the host checks.

**A source the reader works in.** A source may be more than a picture of a site: the admin of the reader's own site, for
example. Mark it `"interactive": true` and its frame keeps the page's own origin (`allow-same-origin`), so its session, storage
and requests work. It may also carry `visibleWhen`, the condition of a block, and is in the switch only while that holds (a read of it that fails changes nothing):

```json
{ "id": "admin", "label": "site.admin", "route": { "method": "get", "path": "/services/{serviceId}/site/admin-frame" }, "field": "url",
  "interactive": true, "visibleWhen": { "route": { "method": "get", "path": "/services/{serviceId}/site/state" }, "field": "hasAdmin", "equals": true } }
```

An interactive source is never the first one and never selects elements. Its route is read only when the reader chooses it, once
per choice and never by a refresh, so it may answer a sign-in link good for one use. The address bar shows its origin alone and
there is no open button; offer a new tab with an action and `openUrlFrom`, since some browsers keep a framed site signed out. Your
page must allow the panel in `frame-ancestors`, and nobody else, and its session cookie must be `Secure; SameSite=None; Partitioned`.
An older host refuses both members, so set `minHostVersion` to `0.19.0`. The note of such a source stands above the frame, not over it.

**Groups of sources.** When the sources are addresses of two things, such as the site and its admin, each live and as a preview, give
every source a `"group": { "id": "admin", "label": "site.admin" }`. A menu then chooses the group and the switch beside it shows the
sources of that group; another group opens at its source of the same label, so the reader stays on the live or the preview side.
Every source has a group or none does, and one group id has one label. An older host refuses the member, so set
`minHostVersion` to `0.20.0`.

**The frame is `sandbox="allow-scripts allow-forms"`.** Scripts run, but the frame has an opaque origin: no cookies or
storage of the site's own, no pop-ups, no top navigation, no access to the panel. A site that needs its own session
will look signed out there, and a site that refuses framing (`X-Frame-Options`, `frame-ancestors`) stays blank, so send
your preview without those headers.

On a developer machine, `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN=http://localhost:8088` in `docker/.env` (the dev compose file maps
it to `PluginPreview__DevelopmentHttpOrigins__0`, and `PLUGIN_PREVIEW_DEV_HTTP_ORIGIN_2` to `__1`, for a second address;
empty means none) allows an exact `http` origin on a loopback host. Outside the Development environment the host refuses to start with it set.

## Chat events

Needs SDK 3.2.0 or later. A `chat` block's streaming route may send these events (`PluginChatEvents`) beside its reply
text, so a reader can see what happened without reading it out of a paragraph. Text is plain and already in the reader's
language. `error` and `done` stay the host's. The reply text itself (`delta`, `message`, an assistant row of `history`) may
use a small Markdown subset: paragraphs, `#` headings, `-` and `1.` lists, fenced code, `**bold**`, `*italic*` and
`` `code` ``. HTML and Markdown links in it stay plain text; send a link with the `link` event.

The block itself takes `send` (a streaming `post` route) and, all optional, `history` (a `get` route answering rows of `{ "role": "user" | "assistant", "text", "links"? }`), `placeholder`, `maxLength` (the longest message), `assistant` (`{ "label" }`, the name that signs each reply, beside the icon the plugin ships (`icon` in the manifest) or a generic mark without one), `intro` (`{ "title", "text" }`) and `suggestions` (`[{ "label", "text"? }]`): an empty chat shows the intro and the suggestions, and pressing a suggestion sends its `text`, or its `label` without one. `refresh` lists the ids of blocks the panel reads again when a turn has ended, successfully or not. Beside the events below, `status` (`{ "text" }`) says what you are doing now and shows inside the reply while it is written, and `link` (`{ "text", "url" }`) attaches a link to the reply under the rule of a link block: the `url` is either a host-relative path (one leading `/`, never `//`, never `/api` or anything below it, no backslash or control character) or an absolute `https` address without user info on one of the page's allowed origins (`externalOrigins`, and in the client panel the `https` origins of the reader's own bound services). Any other address (`http:`, `javascript:`, a protocol-relative or another origin) is checked when the event arrives and the link is left out, while the reply text stays. The panel keeps what the reader typed in the tab until a reply arrives, and gives the text back to the field when a send gets no reply.

```json
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "running" } }
{ "event": "step", "data": { "id": "build", "label": "Building the site", "state": "done" } }
{ "event": "result", "data": { "tone": "success", "title": "Published", "text": "Your site is live.", "actions": [
  { "label": "Open site", "href": "https://example.com/" },
  { "label": "Roll back", "route": { "method": "post", "path": "/services/{serviceId}/site/rollback" }, "confirm": "Roll back?" } ] } }
{ "event": "issue", "data": { "text": "The build failed: the theme is missing." } }
```

- `step` is one row of a list in the reply; sending its `id` again (or its `label`, without an `id`) updates the row.
  `state` is `running`, `done` or `failed`.
- `result` is a card. `tone` is `info` (default), `success`, `warning` or `danger`; at least one of `title` and `text`.
  At most 5 `actions`, each with a `label` and exactly one of `route` (one of your own, called through the host, so an
  undeclared route or a missing permission is refused as usual) or `href` (under the rule of a link block).
  A card stays in the conversation after what it offers has changed, so an action may carry `visibleWhen`: the same
  condition a view block has, except that the event spells the value list `equalsAny` (a C# record cannot have a member
  named `equals`): `{ "route": { "method": "get", "path": "/services/{serviceId}/site" }, "field": "publishVersion",
  "equalsAny": [5] }`. The route is a `GET` route of your own that the page can fill, `field` a dotted path, and
  `equalsAny` one to 20 strings, numbers, booleans or `null`; the action shows only while the field strictly equals one
  of them. The panel reads it when the card is drawn and again whenever a block named in the chat's `refresh` is read
  again (after a turn, and after a card action), and hides the action while it is being read, when the read fails and
  when the condition does not hold. It applies to a route, an `href` and a `resend` action alike. Without it an action
  always shows. A condition the panel cannot read drops the action, since a button meant to hide must never show.
  Your route still decides whether a call is current: the condition is a courtesy to the reader, not the check.
  A row left with no visible action is hidden too.
- `issue` is your own failure, in the danger tone. The stream goes on; end it when you are done.

A panel ignores an event it cannot read. **Stop** cancels the stream: your enumerator's token fires (`EnumeratorCancellation`)
and nothing more is sent. Stop does not undo anything, so observe the token and leave your own work consistent.

## Make the plugin unloadable {#unloadable}

The host loads every plugin in its own collectible `AssemblyLoadContext`. When an administrator updates or removes a
plugin, the host drains it (calls that are running get `Plugins__DrainSeconds` to finish), drops the instance and
unloads the context, so the new version can be loaded without restarting the server. .NET can unload a context only
when nothing outside it still refers to its types, so a plugin that holds on to anything keeps the old version in
memory, and the host then falls back to a restart. To stay unloadable:

- **No static references into host objects that outlive a call.** Do not store the host's services, the SDK's context
  objects, loggers, `HttpClient` instances, delegates or tasks in `static` fields, static events or singletons. Take
  what you need from the constructor or the call and let it go when the call ends.
- **No threads or timers left running after the call.** Do not start a `Thread`, `Timer`, `Task.Run` loop or
  background `Task` that outlives the call, and do not leave anything registered with a host event or a global
  (`AppDomain`, `ThreadPool` or `Console` hooks included). Stop what you start, and observe the cancellation token.
- **Keep nothing alive after the instance is disposed.** `Dispose` (or `DisposeAsync`) must release everything the
  instance created: unsubscribe handlers, cancel and await its own work, close connections and clear caches that sit
  in static state.
- **Never ship `Hostpanel.Sdk.dll`.** The plugin must use the SDK that the host already loaded. A package that carries
  its own copy is refused, and a second copy of the SDK types would also tie the plugin to the old load context.

A plugin that is not unloadable still works. The host then applies the update by restarting itself, and the administrator can use
**Restart now** for a change that was not applied. The cases that always need a restart (a plugin id that was never loaded, a hosted plugin, a changed
plugin type or endpoints capability, a drain that timed out) are listed in
[Applying a plugin change without a shell](../payments/plugins.md#applying-a-plugin-change).

## Package it

Folder layout inside the ZIP:

```
plugin.json                                ← at the root
MyCompany.Hostpanel.Plugins.MyGateway.dll  ← your assembly
plugin.sig                                 ← signature file (required on production servers)
```

**Assembly naming.** The prefix `Innovayse.Hostpanel.` belongs to the host, so a package carrying a DLL under it is refused. The one exception is the plugin namespace `Innovayse.Hostpanel.Plugins.<Name>` (for example `Innovayse.Hostpanel.Plugins.Stripe.dll`), which is how official plugins are named and is always allowed in a package. The dot after `Plugins` is the boundary: `Innovayse.Hostpanel.PluginsX.dll` and `Innovayse.Hostpanel.Plugins.dll` are still host names and are refused. No host assembly is ever named under the plugin namespace (an architecture test guards it), so a plugin can never shadow one. Third-party plugins keep their own prefix, such as `MyCompany.MyGateway`.

Do **not** include the SDK assembly (`Hostpanel.Sdk.dll`) or any assembly the host already provides. The server refuses packages that contain a host assembly (`PLUGIN_HOST_ASSEMBLY_REFUSED`). Give your assemblies names no other plugin uses: a package is also refused (`PLUGIN_ASSEMBLY_CONFLICT`) when one of its DLL or EXE file names, compared without regard to case, is already shipped by another installed or staged plugin, because the loader would bind both plugins to one copy. The rule covers every DLL in the package, shared third-party libraries included (a JSON or HTTP library two plugins both ship counts): if another installed plugin already ships a library of that name, pick a different assembly name or merge the library into your own assembly. Upgrading the same plugin `id` never conflicts with itself. A duplicate plugin `id` is skipped at startup without error, the first loaded version wins (built-in plugins load before uploaded ones).

### Sign the package

Packages loaded from outside the Development and Testing environments must be signed. To skip signature checks, open **Plugins** in the admin panel, choose the **Settings** tab and switch on **Allow unsigned plugins**. The `PluginSigner` tool is part of the Hostpanel repository (`backend/tools/Innovayse.Hostpanel.PluginSigner`), not the SDK. Run it on the **unpacked folder** before zipping. The tool uses `Hostpanel.Sdk.Packaging` (3.1.0) for the signature format, so the signature it writes is checked by the same code the host installs with, and your pipeline can call `PluginSigner` and `PluginSignatureValidator` from that package to verify a signed folder before release.

Generate a key pair. The key file is a base64-encoded private key; store it outside any git working tree (the tool refuses to sign if the key file is inside one):

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen my-key.key
```

Sign the plugin folder:

```bash
dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- sign ./MyCompany.Hostpanel.Plugins.MyGateway my-key.key my-key-id
```

This writes `plugin.sig` into the folder. Zip the folder after signing.

The operator must add the matching public key to `PluginSigning:OperatorKeys` in their deployment environment, or the package will be refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`. When you update a plugin, re-sign the new folder before re-zipping, updating re-checks the signature and the server will refuse a stale or missing `plugin.sig`.

## Test it

Write unit tests for your gateway against a stubbed HTTP client, so no test needs the real payment provider.

For a manual end-to-end test:

<Steps>
<li>

Start a local Hostpanel stack (see [Local development](/developers/local-dev)).

</li>
<li>

Build your class library in Release, sign the output folder with `PluginSigner`, zip it, and upload the ZIP with the **Upload plugin** button on the Installed tab of the Plugins page. In Development and Testing environments unsigned packages load without any switch. On other servers, open **Plugins** in the admin panel, choose the **Settings** tab and switch on **Allow unsigned plugins** to skip signature verification.

</li>
<li>

Restart the server from the "Restart required" banner.

</li>
<li>

Go to **Integrations**, find your plugin card, click **Configure →**, enter the test credentials, save and enable.

</li>
<li>

Create a test client, raise an invoice, and pay it. Verify the payment appears in **Gateway Transaction Log**. If signature verification fails, the upload is rejected with `PLUGIN_UNSIGNED`.

</li>
</Steps>

## Share it

Use semantic versioning (`major.minor.patch`). Include a changelog so operators know what changed. Operators install via the Plugin Manager by uploading the ZIP.

<Callout type="danger">
Never paste live credentials (API keys, secrets) into a screenshot, an issue or a pull request. Use test credentials or mask them.
</Callout>
