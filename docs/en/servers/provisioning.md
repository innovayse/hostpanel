---
title: Provisioning
description: "How Hostpanel creates, suspends and terminates hosting accounts on control panel servers, with auto-management settings and scheduled jobs."
keywords: "provisioning, hosting accounts, suspension, termination, auto-management, scheduled jobs"
---

# Provisioning <Label type="admin" />

Provisioning is the process by which Hostpanel creates, suspends and removes hosting accounts on control-panel servers automatically.

## When an order is paid

When a client pays an order, Hostpanel accepts it and marks each service line as **Pending**. It does not create the hosting account at that moment. The account is created in one of two ways:

- **Client completes the setup wizard**: the client opens the service in the client portal and clicks "Set Up My Service" to enter the domain, username and billing details. Provisioning runs once the setup is saved.
- **Staff press Create**: on a Pending service in the admin panel, click **Create** in the Module Commands card.

The setup wizard is refused until the service's first invoice is paid in full (`SERVICE_FIRST_INVOICE_UNPAID`).

### Server selection

The provisioner selects a server as follows:

1. If the product has a **Server Group**, a server is chosen from that group by the group's fill type. Disabled servers and full servers are skipped, and a Max Accounts of 0 counts as full. A server with no maximum is never full.
   - **LeastFull:** the lowest fill ratio wins; ties go to the default server, then to the larger capacity, then to the first by name.
   - **FillUntilFull:** the default server is used first, then servers with a limit in name order, then servers with no limit as overflow. A server is filled until its maximum, then the next one is used.
2. If the product has no server group, the module must be unambiguous: if only one supported module is in use across all servers, that module's server is chosen with LeastFull, which always applies without a group. If more than one module is in use, the order fails with `PRODUCT_SERVER_GROUP_REQUIRED`.
3. If no eligible server exists, the operation fails with `NO_ELIGIBLE_SERVER`.

The default server is preferred within its group or module when other things are equal. Account counts come from connection tests and the Sync Server Account Counts job, so fill is approximate between syncs.

### What happens on provisioning

<Steps>
<li>

Hostpanel reads the service's domain, username and password. If no password was set, one is generated and saved to the service record before the panel is called.

</li>
<li>

Hostpanel calls the server's control panel API to create the hosting account with the product's **Package Name**. If the product has no package name, the operation fails with `PRODUCT_PACKAGE_MISSING`.

</li>
<li>

On success the service becomes **Active**, the billing period starts, and the provisioning reference is stored on the service record.

</li>
</Steps>

A retry is safe: if an earlier attempt for the same service created the account, Hostpanel adopts it and sets the service's password on it. An account the service did not create is never adopted, even when the username and the domain match: provisioning fails with `PROVISIONING_USERNAME_TAKEN` when the username is found in use before the create, which another username solves, and with `PROVISIONING_ACCOUNT_CONFLICT` when the create itself meets the account. If the account does belong to the client, add it as an existing service. When the panel refuses the request the answer is `PROVISIONING_UPSTREAM_FAILED`. When the panel cannot be reached or its answer is lost, nobody knows whether the account was created, and the answer is `PROVISIONING_OUTCOME_UNKNOWN` (503): the service stays Pending and a later retry adopts the account if it exists. A panel plugin that cannot say beforehand whether a username is free is the exception: its account is then left to staff.

If the service record has no domain or username yet, provisioning fails with `SERVICE_HOSTING_DETAILS_MISSING`. Attempting to run provisioning on a service that is not in Pending status returns `SERVICE_NOT_PENDING`.

On success the client receives the `service-provisioned` email.

### Virtual servers

When the server's module is served by a virtual server plugin (a plugin that declares `virtualServer`), the same lifecycle creates, suspends, unsuspends, terminates and changes the plan of a virtual server instead of a hosting account: **Create** asks the plugin to create a server named after the service's domain, with the product's **Package Name** as the plan and the service's password as the root password; **Suspend**, **Unsuspend**, **Terminate** and **Change Package** go to the same server by its stored reference. Servers of an activated virtual server plugin are offered to orders like the servers of a hosting panel. The answers use the same codes (`PANEL_OPERATION_NOT_SUPPORTED` when the plugin does not support an action, `PANEL_PLUGIN_UNAVAILABLE` and `PANEL_PLUGIN_CONFLICT` as for a panel plugin). **Test connection** on the server works the same way. The product stores the plan (its **Package Name**) and the image the server is created from; a product that names no image creates the server without one, and a plugin that needs one refuses the create. If the platform generates the root password, the service stores that one. The client's own actions on the server (power, rebuild, root password, console, usage) are not part of the lifecycle: they are run by the client from the portal, see [Virtual server controls](../customers/services.md#virtual-server-controls), and are refused with `SERVICE_NOT_ACTIVE` unless the service is Active. See [Virtual server plugins](../developers/write-a-plugin.md#virtual-server-plugins).

#### Choosing the plan and the image {#choose-plan-and-image}

On the product form, choose a **Server Group** that holds a server of a virtual server platform and the form reads that platform's plans and images (`GET /api/admin/servers/{id}/virtual-server/plans` and `/images`, staff only). Pick the **Plan** (stored as the **Package Name**) and the **Image** the server is created from, and optionally tick the **Images a client may rebuild from**: a client's rebuild is then limited to those images, and with none ticked every image the platform lists is allowed. The platform's own list stays the authority, so an image the platform no longer lists is never sent, whatever the product says. A server that no virtual server plugin serves answers `SERVER_NOT_VIRTUAL_SERVER`, a platform that cannot list answers `PANEL_OPERATION_NOT_SUPPORTED` (the form then keeps the plain **Package Name** box), and products made before images were chosen keep working unchanged.

#### Locations {#virtual-server-locations}

When the platform lists its locations, the product's **Locations** say where a new server is created: none leaves it to the platform's default, one fixes it, and several let the client choose one when ordering. The order page, the free trial and a direct order all resolve the location the same way: the product's fixed location, or the client's choice when the product allows it and the platform still offers it with the product's plan (the list comes from `GET /api/public/products/{id}/locations`). Anything else is refused with `PRODUCT_LOCATION_INVALID`, so an order never carries a location the server could not be created in. The resolved location is stored on the order line and on the service, sent to the plugin on **Create**, and shown on the order, the service in the admin and the service in the client portal, by the name the platform gives it (or its id when the platform no longer lists it). The same plan in two locations is two separate lines in the cart. **Add existing service** asks for the location when the product lets one be chosen and checks it the same way.

#### Reconciling a virtual server platform {#reconcile-virtual-servers}

**Platform servers** on a server's row action menu lists every server the platform holds (`GET /api/admin/servers/{id}/virtual-server/remote-servers`) and sets it against the services that stand on that server: **Linked** to service #N, **Not linked to a service**, or **Missing on the platform** (a live service whose server the platform does not list). The comparison matches the reference the platform lists the server under with the service's stored reference. It only reads: nothing on the platform or on a service is changed, so what to do about a difference is yours to decide. It needs a plugin that declares `virtualServerList`; without it the platform answers `PANEL_OPERATION_NOT_SUPPORTED` and the dialog says it cannot compare.

### Failed domain registrations on the same order

When an order contains both a hosting service and a domain, and the domain registration fails, the domain's cost is refunded automatically (through the original gateway or as credit). The hosting service is still provisioned.

## The Module Commands card

The **Module Commands** card on a service's detail page shows the actions available for the current status.

| Service status | Available commands |
|----------------|--------------------|
| Pending | **Create**, **Terminate** |
| Active | **Suspend**, **Terminate**, **Change Package**, **Change Password**, **Sync with panel** |
| Suspended | **Unsuspend**, **Terminate**, **Sync with panel** |
| Terminated | (shows Termination Date field only) |

The **Open** button at the top of the service page (title **Open control panel**) is available on a service that is not Terminated and has a provisioning reference. It works the same for every panel: Hostpanel asks the provider that serves the server for a single sign on link and opens it in a new tab. When a panel plugin serves the server, the button shows that plugin's icon, named after the plugin; it shows the generic icon when the plugin ships no icon.

Hostpanel judges the link itself, whatever the panel is: it is opened only when it is an `https` address with no user name or password, on the server's own host name (or the host its API is dialled at). Any other link is refused with `SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED`, and nothing of it is logged. A panel that cannot issue a link or does not answer gives `SERVICE_PANEL_SSO_UPSTREAM_FAILED`; a panel plugin that refuses answers its own code, for example `PANEL_PLUGIN_UNAVAILABLE` when the plugin is switched off or not configured. The toast shows the sentence of the code.

Some panels offer no way to sign a person in from outside. When the plugin that serves the server answers that single sign on is not supported (`PANEL_OPERATION_NOT_SUPPORTED`) and declares `provisioningPanelLogin`, the button opens a dialog instead: the panel's sign in page as a link that opens in a new tab, the user name, the domain and the server of the account. It never shows a password and never submits a form for you. The same route (`GET /api/provisioning/{id}/panel-login`) answers the details. A panel that offers neither shows the sentence of the sign on refusal.

**Change Package** and **Change Password** require a provisioning reference to be set (i.e. the account was created successfully). Without one: `SERVICE_NOT_PROVISIONED`. Without a server assigned: `SERVICE_NO_SERVER_ASSIGNED`. Panel refusals return `SERVICE_PACKAGE_UPSTREAM_FAILED` or `SERVICE_PASSWORD_UPSTREAM_FAILED`.

When the plugin that serves the server can list the packages of its panel (it declares `provisioningPanelPackages`), **Change Package** offers them in a list to choose from (`GET /api/provisioning/{id}/packages`). A panel that cannot list answers `PANEL_OPERATION_NOT_SUPPORTED` and the dialog keeps the field where the package name is typed in; a panel that fails answers `SERVICE_PACKAGES_UPSTREAM_FAILED`.

**Sync with panel** reads the service's account from its panel once and brings the panel in step with the service. The service is the source of truth: the panel's status is changed to match the service (active or suspended), its package is changed to the product's **Package Name**, and the password stored on the service is set on the panel only when you tick **Also set the panel password**. The IP address the panel reports is recorded on the service as its **Assigned IP**. The domain and the username are never changed on the panel: a difference is only reported. The dialog lists every field as in step, applied, failed or cannot be reconciled. It needs a panel plugin that declares `provisioningPanelAccount`; a plugin without it answers `PANEL_OPERATION_NOT_SUPPORTED`, and a panel that cannot be read answers `SERVICE_PANEL_SYNC_UPSTREAM_FAILED`. The same read runs once right after an account is created, to fill in the **Assigned IP**; when the panel cannot answer it, the service is still active and the address stays empty.

**Terminate** always shows a confirmation dialog before proceeding.

Staff can also change the status directly with the **Status** drop-down in the same card without calling the panel, useful for correcting a record.

## Suspension

A service is suspended in two ways:

- **Manually by staff**: click **Suspend** in Module Commands.
- **Automatically by the billing job**: the **Suspend Overdue Services** job suspends services whose invoices are overdue beyond the `billing.renewal.suspend_after_overdue_days` grace period.

Hostpanel calls the panel first and updates its own record only after the panel confirms. A panel refusal returns `SERVICE_SUSPEND_UPSTREAM_FAILED`.

When a service is suspended, any SSH keys the client had installed on the server are removed automatically.

<Callout type="warning">
Suspend through Hostpanel, not directly in the control panel. A panel-side suspension locks the password but does not stop a key from logging in. Suspending in Hostpanel removes the keys.
</Callout>

**Unsuspend** re-installs the SSH keys on the server after the panel confirms. Panel refusal returns `SERVICE_UNSUSPEND_UPSTREAM_FAILED`.

## Termination

A service is terminated in three ways:

- **Manually by staff**: click **Terminate** in Module Commands.
- **Automatically at end of billing cycle**: tick **Auto-Terminate End of Cycle** on the service's Auto-Management tab and optionally set a **Termination Reason**.
- **Automatically after long suspension**: the **Auto-Terminate Suspended** job terminates services that have been suspended for more than `billing.renewal.terminate_after_suspended_days` days.

When a service is terminated manually, Hostpanel contacts the panel first. If the panel refuses, it returns `SERVICE_TERMINATE_UPSTREAM_FAILED` and the service remains unchanged, no status change is written. If the panel accepts, the service is set to Terminated and the SSH keys are revoked.

If the panel refused and the service stayed as it was, the daily auto-terminate job retries when the service is next due for auto-terminate, and staff receive the `service-termination-failed-admin` email at that point.

`SERVICE_TERMINATE_NOT_ALLOWED` is returned when attempting to terminate a service that is already Terminated.

## Auto-Management settings

On the service's **Auto-Management** tab:

| Setting | What it does |
|---------|--------------|
| Automatic billing | Enables renewal invoice generation, overdue suspension and auto-termination for this service |
| Override Auto-Suspend | Prevents the billing job from suspending this service automatically |
| Suspend Until | Date after which auto-suspend can resume (only when Override Auto-Suspend is on) |
| Auto-Terminate End of Cycle | Terminates the service at the end of the current billing period |
| Termination Reason | Note recorded with the auto-termination (only when Auto-Terminate End of Cycle is on) |

## Scheduled jobs

| Job (`Cron` class) | Default time (UTC) | What it does |
|--------------------|--------------------|--------------|
| Sync Server Account Counts (`SyncServerAccountCountsCron`) | 06:00 | Updates the live account count shown on each server row |
| Auto-Terminate Suspended (`AutoTerminateSuspendedCron`) | 08:00 | Terminates services suspended for non-payment past `billing.renewal.terminate_after_suspended_days` days, then terminates services set to auto-terminate at end of cycle |
| Suspend Overdue Services (`SuspendOverdueServicesCron`) | 09:00 | Suspends services whose invoice has been overdue for more than `billing.renewal.suspend_after_overdue_days` days |

The job times are set in `ScheduledJobs` options. Go to **Settings → System Settings** to change the billing thresholds:

<SettingTable :settings="[
  { name: 'billing.renewal.suspend_after_overdue_days', type: 'number', default: '3', description: 'Days an invoice may stay overdue before the services on it are suspended. Range: 0 to 90.' },
  { name: 'billing.renewal.terminate_after_suspended_days', type: 'number', default: '14', description: 'Days a service suspended for non-payment stays suspended before it is terminated and its hosting account removed. Range: 1 to 90.' }
]" />
