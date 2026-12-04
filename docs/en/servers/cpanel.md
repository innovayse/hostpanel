---
title: cPanel servers
description: Install the cPanel and WHM plugin so Hostpanel creates and manages hosting accounts on a cPanel server.
---

# cPanel servers <Label type="admin" />

cPanel is not built into Hostpanel. It works through the **cPanel & WHM** plugin (`hostpanel-cpanel`, plugin id `cpanel`), which manages cPanel accounts through the WHM API 1. One service is one cPanel account. One plugin serves every cPanel server.

<Callout type="warning">
Without the plugin installed and switched on, a server whose module is cPanel answers
`PANEL_PLUGIN_UNAVAILABLE` and nothing is provisioned on it; the host has no fallback. The plugin
is tested against a stub WHM server only, not yet against a live one. Try it on a test server
before you use it for customers, and report what you find.
</Callout>

## Install the plugin

1. Open **Plugins** in the admin panel. Find **cPanel & WHM** in the **Browse** tab of the plugin
   marketplace and install it, or upload the plugin package with **Upload plugin**. See
   [Plugin registry](../operators/plugin-registry) for both ways.
2. Switch the plugin on in **Integrations**. A newly installed plugin is loaded at the next start.
3. Open the plugin's settings and review them, see [Plugin settings](#plugin-settings).

The plugin needs Hostpanel 0.10.0 or later. When you upgrade from a release that had cPanel built in,
the servers that used the cPanel module and the old `integration:cpanel:*` settings are moved to the
plugin for you, so after you install the plugin they keep working. Until you install it, those
servers answer `PANEL_PLUGIN_UNAVAILABLE`.

## What it does

| Action in Hostpanel | WHM API 1 function |
|---|---|
| Create | `createacct` with `username`, `domain`, `password` and `plan` |
| Suspend | `suspendacct` with `user` and `reason` |
| Unsuspend | `unsuspendacct` with `user` |
| Terminate | `removeacct` with `username` |
| Change package | `changepackage` with `user` and `pkg` |
| Change password | `passwd` with `user` and `password` |
| Log in to cPanel | `create_user_session` with `user` and `service=cpaneld` |
| Test connection | `version`, then `listaccts` to count accounts |
| Account lookup, usage and listing | `listaccts` |
| Package list | `listpkgs` |

The product's **Package** must be the exact name of a WHM package on the server. The plugin also
reads accounts, so [adding an existing account](./existing-account) and **Sync with panel** work on
cPanel servers.

## Create an API token in WHM

1. Sign in to WHM as `root`, or as a reseller that owns the accounts.
2. Go to **Development > Manage API Tokens** and click **Generate Token**.
3. Give it a name, for example `hostpanel`. Copy the token. WHM shows it only once.

A reseller token can only manage the reseller's own accounts.

## Add the server in Hostpanel

Go to **Servers**, click **Add New Server** and fill the **General** tab as for any server. On the
**Details** tab:

| Field | Value |
|---|---|
| Module | cPanel (offered once the plugin is installed) |
| Username | The WHM user that owns the token, for example `root` |
| API Token | The token from WHM |

The **Password** field is not used for cPanel. A server saved with only a legacy access hash is
signed with that hash, but an API token is the right choice. The API token is stored encrypted with
`ENCRYPTION_KEY`, like the other server secrets, and is never written to a log.

Then click **Test Connection**. A working token shows the WHM version and the account count. A
rejected token, or a refused `version` or `listaccts` call, is reported as an authentication failure,
any other failure as unreachable, and a server with no usable address, user or token as not
configured, and nothing is sent. A server that shows as unreachable even though the token is right
usually presents a self signed certificate, see [Security notes](#security-notes).

## Plugin settings

These are the defaults the plugin uses for a server whose own record leaves the value empty. A value
on the server record always wins. Change them on the plugin's settings page.

| Setting | Default | Use |
|---|---|---|
| `whm_port` | `2087` | The WHM API port |
| `cpanel_port` | `2083` | The port account owners sign in to cPanel on. A single sign-on link on any other port is refused |
| `api_username` | `root` | The WHM user |
| `api_token` | none | The WHM API token (secret) |

## What the plugin checks before it calls WHM

- The account username of a new account must be 1 to 16 lowercase letters and digits and start with
  a letter. The domain must be a well formed domain name. The password and the package must not be
  blank. All of it is checked before any request, so WHM is not called with a bad value.
- An account that already exists under the username is never built on. It is reported with its
  primary domain, and Hostpanel adopts it only when the domain is the service's own.
- A reseller account cannot be created, and a listing of resellers only is not supported.
- A reply from WHM larger than 16 MB is treated as an unreadable reply, and WHM has 120 seconds to
  start answering.

## How retries behave

- Create: when WHM refuses, the plugin looks the account up once more. An account that is there is
  reported as already applied. A package that WHM does not list is reported as an unknown package.
- Suspend and unsuspend: WHM reports whether an account is suspended, so an account already in the
  asked state is reported as done without a command.
- Terminate: an account WHM positively does not hold is reported as done. A refusal is accepted only
  when a second lookup shows the account gone.
- Change package: an account already on the package is reported as done without a command.
- Change password: WHM never reveals a password, so a refusal cannot be checked afterwards and is
  reported as a refusal.
- If the plugin cannot read WHM's answer (no connection, a timeout, an error status or a body that is
  not a WHM reply), it never assumes the account is gone or created. The call fails as a temporary
  error and the host retries; the service stays Pending until a retry settles it.

WHM's own error text, the token, passwords and login links are never shown or logged, because they can
name the account.

## Security notes

- Every WHM call is a POST and its arguments, including the account password of `createacct` and
  `passwd`, travel in the request body, not in the URL, so WHM's access log and any proxy in front of
  it do not record the password. The call is signed with the API token in an `Authorization` header.
- WHM must present a certificate that Hostpanel trusts, issued by a public authority or by one your
  Hostpanel host trusts. WHM ships with a self signed certificate, and Hostpanel does not bypass
  certificate checks, so a server that still uses it shows as unreachable when you test the
  connection. Install a trusted certificate on WHM first.
- Single sign-on links from `create_user_session` are single-use and expire. WHM does not bind them
  to the browser's address. The plugin hands a link out only when it is an `https` address with no
  user name or password in it, its host is the server's own host name, IP address or WHM address, and
  its port is the cPanel port. The browser is given the checked address in its parsed form. Any other
  link is refused, and nothing of the link is logged. A target path is not mapped: the link opens the
  cPanel home page.
- A reply from another scheme, host or port than the server's (a redirect) is refused unread.
- WHM calls go through the outbound address guard, like the other panels. A server on a private
  address needs a [private network route](./servers#private-network-routes).
