# hostpanel-ssh-key-agent

A small, dependency-free Python 3 helper that lets HostPanel add, list and revoke customers'
ED25519 public keys in their hosting accounts' `~/.ssh/authorized_keys`. It is installed once on
each managed server, by that server's administrator, with a one-command installer HostPanel
generates. Nothing in it is specific to one hosting company, network or server.

## Supported providers

| Profile | Status | Account checks on top of the generic ones |
|---|---|---|
| `generic-linux` | Built in agent profile with website and PHP helpers (1.6.0+, `providers/generic-linux/`). HostPanel serves it for the plain Linux server module. | passwd identity checks and the suspension lock only. |
| A hosting panel | Supported when the panel plugin ships a profile. | The plugin ships `profiles/<name>.conf` plus, if it needs one, root-owned helpers in `providers/<name>/` (one may answer `account_check_command`). HostPanel adds them to the install bundle and maps the server module to the profile the plugin names in its manifest. Nothing panel specific is in this agent. |

HostPanel only offers SSH key management on servers whose module maps to a profile (the plain Linux
module, or a module served by a panel plugin that ships one). Every other server answers "not available for this type of
hosting" to customers.

## Setting up a server (HostPanel admin → Servers → *SSH*)

1. **Connection.** Enter where customers connect (SSH hostname and port) and where HostPanel
   reaches the agent (agent host, port, management user: `hpsshkeys` by default). Save.
2. **Install.** *Generate identity*: HostPanel creates an ED25519 key pair for this server only,
   stores the private key encrypted, and shows a one-command installer. Run it as root on the
   server. It downloads the agent bundle from your HostPanel, **stops unless the SHA256 matches the
   value shown in the authenticated admin panel**, unpacks to a fresh temporary directory and runs
   `install.sh --provider <profile> --binding <id> "<public key>"`. The installer prints the
   server's host key fingerprints. Paste it into an SSH session: a hosting panel's browser terminal drops `$`
   variables and repeats input, which breaks the command.
3. **Host key.** *Read host key*: HostPanel shows the key the agent endpoint presents (without
   authenticating). Compare it with what the installer printed; if identical, *Use this
   fingerprint* and save. Connections presenting any other key are refused.
4. **Test.** The agent must answer **and** report the binding of this server record. An agent
   installed for another record is reported as `binding_mismatch`.
5. **Enable.** Refused by the API until a test with the saved settings succeeded, and refused if
   another enabled server already uses the same agent host and port. Changing the agent host,
   port, user, key or pinned fingerprint clears the test.

*Rotate identity* issues a new key (same binding) and switches customer access off until the
installer is run again. *Advanced* lets an administrator paste an existing private key instead.

## Network

HostPanel needs TCP access from its API host to the agent host and port. Any of these works:

* a private network or VPN between HostPanel and the server (recommended);
* the server's ordinary SSH port over the internet, ideally restricted by firewall to HostPanel's
  source address.

Either way the connection is authenticated by the per-server key, the host key is pinned, and the
management account can do nothing but run the agent. No VPN is required by the software.

Set `SSH_AGENT_SOURCE_ADDRESSES` on the HostPanel deployment to the address managed servers see its
connections come from; Servers → SSH then shows the exact CSF, firewalld and ufw lines that allow only
that address on the agent port, and the `PerSourcePenaltyExemptList` line for sshd. With a VPN, enter the
server's VPN address as the agent host; the host HostPanel runs on must itself be in the VPN.

**OpenSSH 9.8 and later** refuse an address for a while after failed or unauthenticated
connections (`PerSourcePenalties`, on by default). *Read host key* is such a connection, and so is
every call made with a rotated key before the installer has run again; repeated, they can lock
HostPanel out of the server for up to ten minutes, which customers see as "could not be reached".
Add HostPanel's source address to `PerSourcePenaltyExemptList` in `sshd_config`. `install.sh` and
`install.sh --check` print a warning when penalties are on and no address is exempt; they never
change sshd themselves.

## How HostPanel reaches the agent

```
HostPanel ──ssh (pinned host key, per-server ED25519 key)──▶ hpsshkeys@server
   authorized_keys: restrict,command="sudo -n /usr/local/sbin/hostpanel-ssh-key-agent" <key>
   sudoers:         hpsshkeys ALL=(root) NOPASSWD: /usr/local/sbin/hostpanel-ssh-key-agent ""
```

`restrict` removes pty, port/agent/X11 forwarding and user rc; the forced command ignores whatever
the client asks to run; sudo allows that exact path with no arguments. The request travels on
stdin as one JSON document; the agent never executes a shell or takes a path from the request.

## Contract (version 1)

| Request | Success response fields |
|---|---|
| `{"v":1,"op":"ping"}` | `agent_version`, `provider`, `binding`, `capabilities` (1.5.0+: the ops of "Websites and databases" this server has a helper for; 1.6.0+: and, when the provider ships a `capabilities` helper, that lists), `php_versions` (the php versions the server offers, sorted, for example `["8.1","8.2","8.3"]`; `[]` without a `php-versions` helper), `php_cli` (1.6.0+: version to absolute CLI path for the versions whose helper line names one, `{}` otherwise), `host_key` (1.8.0+: the server's public ED25519 host key line without a comment, read from `host_key_file`; absent when none is readable) |
| `{"v":1,"op":"status","account":"u"}` | `shell_enabled`, `managed_keys`, `unmanaged_keys`, `reason` when disabled |
| `{"v":1,"op":"list","account":"u"}` | `keys: [{key_id, fingerprint}]`, `unmanaged_keys` |
| `{"v":1,"op":"add","account":"u","key_id":"<uuid>","public_key":"ssh-ed25519 …","from":["203.0.113.7","198.51.100.0/24"]}` (`from` optional, 1.8.0+) | `key_id`, `fingerprint`, `changed`, and since 1.8.0 `host_key` as on ping |
| `{"v":1,"op":"revoke","account":"u","key_id":"<uuid>"}` | `key_id`, `changed` |
| `{"v":1,"op":"ensure-website","account":"u","hostname":"h","docroot":"d","php":"8.3","link_root":true}` (1.5.0+; `php`, `link_root` optional) | `changed`, and since 1.6.0 `php_cli` (absolute path of that version's CLI) when `php` was given and the helper names it |
| `{"v":1,"op":"remove-website","account":"u","hostname":"h"}` (1.5.0+) | `changed` |
| `{"v":1,"op":"ensure-database","account":"u","label":"l"}` (1.5.0+) | `created`, `database`, `username`, `password` (only when `created` is true) |
| `{"v":1,"op":"remove-database","account":"u","label":"l"}` (1.5.0+) | `changed` |

Every response carries `"v":1` and `"ok"`. Refusals are `{"ok":false,"error":"<code>"}`:
`invalid_request`, `unsupported_version`, `unknown_operation`, `request_too_large`,
`invalid_account`, `account_not_found`, `account_not_eligible`, `account_suspended`,
`invalid_key`, `duplicate_key`, `key_id_conflict` (also: the same key id with another `from` list), `too_many_keys`, `ssh_disabled`, `unsafe_path`,
`file_too_large`, `timeout`, `internal_error`; from the optional ops: `not_supported`, `site_not_owned`,
`account_exists` (1.4.0+), and since 1.5.0 `website_conflict`, `php_version_unsupported`, `website_failed`,
`database_failed`, `database_limit`. Unknown request fields are refused. `add` and
`revoke` are idempotent by `key_id`. Fields added since 1.0 (`provider`, `binding`, `reason`) are
additive; older HostPanels ignore them and older agents simply omit them.

## Safety properties

* **Account boundary**: strict name pattern; must exist in passwd; `uid >= min_uid`; not on
  `deny_accounts`; home exactly `<home_root>/<dir>`. The path comes from passwd, never from the
  request. Provider checks (panel account, suspension, group, opt-in list) run before anything is
  written; suspension and eligibility only gate *receiving* keys: `list` and `revoke` keep
  working, so access can always be removed.
* **Least privilege for file work**: the root parent validates, takes a per-account `flock`, then
  forks a child that drops to the account's uid/gid before touching any file.
* **Symlink / traversal**: `.ssh` and `authorized_keys` are opened with `O_NOFOLLOW` relative to
  directory descriptors; a foreign-owned or non-directory `.ssh` is `unsafe_path`.
* **Atomic writes**: `O_EXCL` temp file, `fsync`, `rename`, `fsync` of the directory.
* **Only its own keys**: managed lines are `ssh-ed25519 <blob> hostpanel:<key_id>`, with `from="<sources>" ` in front when the key was added with sources (1.8.0+: 1 to 16 distinct plain IPv4 or IPv6 addresses or CIDR networks with zero host bits, nothing else, so no host name, wildcard, negation or quote reaches the line); keys added by
  other means are counted but never listed, changed or removed.
* **Timeouts**: 10 s for stdin, 60 s per request, so a silent client cannot pin a root process.
* **Audit**: every `add`/`revoke` is appended to the root-only audit log, with fingerprint, never
  key material.

## Per-server policy (`/etc/hostpanel-ssh-key-agent/agent.conf`)

| Setting | Effect |
|---|---|
| `provider`, `binding` | Reported by ping. Set by the installer. |
| `account_check_command` | Absolute path of a root-owned helper run as `helper <account>` (no shell, empty environment, 10 s timeout). Exit 0 = panel account, 1 = not one, anything else = fault. |
| `check_shadow_lock` | A locked password (`usermod -L`) makes the account `account_suspended`. `!!`/`*` alone is not a lock. |
| `ssh_group` | Only members may receive keys, set it when only one group may log in over SSH (e.g. a jailed-shell group). |
| `eligible_list` | Root-owned, not group/world-writable file, one account per line: an SSH opt-in list. |
| `helper_dir` | Absolute directory of the provider helpers behind the 1.5.0 website and database ops (default `/usr/local/libexec/hostpanel-ssh-key-agent`). A missing helper makes its op `not_supported`. |
| `host_key_file` | Public host key reported by ping and add (1.8.0+), default `/etc/ssh/ssh_host_ed25519_key.pub`. Point it at the key of the sshd the customers connect to. Empty, a missing file, or a file that is not exactly one ED25519 key line reports no host key. |
| `web_server` | `apache` or `nginx`, read by the generic-linux helpers (1.6.0+). Empty: the one that is running. Set it when both or neither is running, or the website ops are refused. |
| `shared_zones` | Comma-separated zones (`sites.example.com`), read by a provider's `ensure-website` helper, not by the agent itself (the CWP plugin's helpers from its next release). Under such a zone a helper also accepts the companion site beside the account's domain (`intera-stage.sites.example.com` for `intera.sites.example.com`). Keep it equal to HostPanel's "Shared zones" hosting setting. Empty: only the account's domain and its subdomains. |

## Jailed SSH enrolment (`jail_enrol`, agent 1.2.0+)

Off in the agent's defaults and in the `generic-linux` profile; turn it on per server once jailkit and the chrooting sshd are in place. With `jail_enrol = true` a customer gets SSH by adding their first key in
HostPanel; nobody runs anything on the server by hand. It assumes the customer sshd chroots
`jail_group` into `jail_root/%u` (for example `Match Group sftp-ssh` with
`ChrootDirectory /home/jail/%u`) and that jailkit is installed. Without jailkit the first key add of every account is refused (`internal_error`) before anything is written, so no key lands that cannot log in; `install.sh --check` says so in one line.

The `generic-linux` profile turns it on (agent 1.9.0+). Each jail's `/etc/profile`, which a bash login shell reads (created when the jail has none), gets one marked block that sets `TMPDIR` to the account's own `tmp` folder in its home, which `ensure-website` creates. `install.sh --check` also warns when `/tmp` is not sticky and when `/proc` has no `hidepid=2`.

| Key | Default | Meaning |
|---|---|---|
| `jail_enrol` | `false` | Enrol on the first key, withdraw on the last. |
| `jail_root` | `/home/jail` | Parent of every jail; root-owned. |
| `jail_group` | `sftp-ssh` | Group the customer sshd chroots. Leave `ssh_group` empty when this is on. |
| `jail_sections` | none, the profile sets it (`generic-linux`: `basicshell,extendedshell,editors,netutils,terminfo`) | `jk_init` sections copied into a new jail. No built in default: enrolment with none is refused (`internal_error`). With `jail_enrol` on, `install.sh --check` warns for each section missing from `/etc/jailkit/jk_init.ini`. |
| `jail_shell` | `/bin/bash` | Login shell set on enrolment. |
| `jail_extras` | none in `generic-linux` (the `jail-extras` helper lists the deploy tools); a panel plugin's profile sets its own | Paths copied into the jail with `jk_cp -f` (binaries bring their libraries) when the jail lacks one or its host copy changed (missing in the jail, another size, or newer in whole seconds); paths missing on the host are skipped, and an entry already in place costs no copy. Added to what the provider's `jail-extras` helper lists (see "A jail for site deployers"), and the private key check covers both. An entry that is or contains (symlinks followed) private key material is refused: a `private` directory (such as `/etc/pki/tls/private`), or a file named `*.key`, `ssh_host_*_key`, `privkey*.pem`, `*.p12`, `*.pfx` or `*.jks`. Enrolment fails with `internal_error` before anything is built, and `install.sh --check` warns (exit 1 of `hostpanel-ssh-key-agent --check-config`; any other exit is reported as a failed check). The safe trust paths for outgoing TLS (git, curl) are listed in `SAFE_TRUST_PATHS` of the agent, which `--check` prints, and in the `jail_extras` entry of [the server documentation](../../../docs/en/servers/ssh-key-agent.md); never list `/etc/pki/tls`. |
| `systemd_unit_dir` | `/etc/systemd/system` | Where the home bind-mount unit is written. |

While it is on, an account that passes every other check reports `shell_enabled: true` even
before it is jailed, because adding a key is what gives it SSH. Suspended and denied accounts
are never enrolled.

**On `add`, before the key is written** (each step skipped when already done; any failure
refuses the add with `internal_error` and writes no key):

1. `jk_init -f -j <jail_root>/<user> <jail_sections>` when the jail has no `etc/`.
2. The user is appended to the jail's own `etc/passwd` and `etc/group`.
3. `<jail>/home/<user>` is created and the real home is bind-mounted onto it by a persistent
   unit (`systemd-escape -p --suffix=mount`, `What=/home/<user>`, `Options=bind`), then
   `systemctl enable --now`. Customer files are never moved or copied.
4. `usermod -aG <jail_group> <user>`, and `usermod -s <jail_shell> <user>` if the shell was a
   disabled one.

**On `revoke` of the last managed key**, when the account is in `jail_group` and has no
hand-installed keys either: `gpasswd -d <user> <jail_group>`, and `usermod -s /sbin/nologin` if
the shell is still `jail_shell`. The jail and its mount stay, so the next key re-enables SSH at
once. Both events are written to the audit log (`jail_enrol`, `jail_withdraw`).

To remove a jail entirely: `systemctl disable --now <unit>`, delete the unit file and
`systemctl daemon-reload`. **Before deleting anything**, check that `findmnt -R <jail_root>/<user>`
prints nothing: while the bind mount is active, `<jail_root>/<user>/home/<user>` *is* the
customer's website, and `rm -rf` on the jail would delete it. Only when nothing is mounted, remove
the jail with `rm -rf --one-file-system <jail_root>/<user>`.

## A jail for site deployers (`jail-extras`, agent 1.7.0+)

A bare jailkit tree holds a shell and little else, so a jailed account could not deploy a site. The `generic-linux`
profile ships the `jail-extras` helper (`providers/generic-linux/jail-extras`, run as root, read only). On every
enrolment the agent runs it with `SAFE_TRUST_PATHS` as arguments and copies what it prints into the jail, on top of
`jail_extras`:

* the deploy tools that are installed, resolved with `command -v`: flock, setsid, nohup, awk, basename, cut, find, grep,
  head, ln, mkdir, mktemp, mv, readlink, rm, sed, sha256sum, sort, tail, tar, touch, tr, curl, gzip, gunzip, mysql,
  mysqldump and base64, plus rsync and unzip when they are present;
* every installed PHP CLI (the same detection `php-versions` uses, see `hp-common.sh`) with its ini directory, its
  directory of additional ini files, the directories the links in it lead to (where Debian keeps the module files) and
  its extension directory, all asked of the CLI itself;
* the CA bundle found in the trust directories it was given: `ca-certificates.crt`, `ca-bundle.crt` or
  `tls-ca-bundle.pem`, and the target of a link.

`jail_extras(config)` in the agent unions the helper's paths with the configured ones (absolute plain paths only, no
duplicates) and is the only place that does. Enrolment and `install.sh --check` (`--check-config`) both run the private
key check, `unsafe_jail_extras`, over that union, so a key the helper would expose fails the enrolment with
`internal_error` exactly like a configured one. A server without the helper, or one whose helper fails, gets just the
configured paths. Run it by hand to see a server's list: `jail-extras /etc/ssl/certs /etc/pki/tls/certs`.

`ensure-website` (1.10.0+) refreshes the extras of an account that is already jailed, through `refresh_jail_extras`,
the same private key check and stale copy enrolment uses: a PHP CLI installed after the account was enrolled reaches
the jail its deploys run in. An account that is not jailed is never jailed by it. A failed refresh (a private key in
the list, a missing jail, `jk_cp` failing) fails the op with `internal_error`, audited like a failed enrolment; the
website is already set up and a retry repeats both steps.

The jail sections are the profile's choice: `profiles/generic-linux.conf` sets
`jail_sections = basicshell,extendedshell,editors,netutils,terminfo`, and a panel plugin's profile sets its own sections and
extras; the agent has no built in default for either. `install.sh --check` warns, by name, for each configured section
that `/etc/jailkit/jk_init.ini` does not define when `jail_enrol` is on, and with one line when jailkit is not installed at all (set `jail_enrol = false` in `agent.conf` for a server that will not have it).

## Removing the jail of a deleted account (`remove-jail`, agent 1.4.0+)

`{"v":1,"op":"remove-jail","account":"<user>"}` runs before the usual account checks, because the account is gone by
design: it answers `account_exists` (and changes nothing) while the passwd entry exists, then disables and deletes the
jail's home mount unit, refuses if anything is still mounted inside the jail, and removes `<jail_root>/<user>` with
`rm -rf --one-file-system`. Answer: `{"ok":true,"removed":true|false}`. HostPanel sends it after a hosting account was
terminated on the panel; an older agent answers `unknown_operation`, which HostPanel only logs.

## Websites and databases (`ensure-website`, `remove-website`, `ensure-database`, `remove-database`, agent 1.5.0+)

Four ops that give a hosting account a website (vhost, document root, php-fpm pool) and databases, without HostPanel
knowing anything about the panel underneath. Each runs a provider helper from `helper_dir` (default
`/usr/local/libexec/hostpanel-ssh-key-agent`) whose name is the op's name; no helper on the server means the op answers
`not_supported`, and `ping` lists the ops that have one in `capabilities`. The `generic-linux` profile ships all four in
`providers/generic-linux/` (plus the shared `hp-common.sh`), and a panel plugin's profile may ship its own. Like every op they run after the account checks and under the
account's lock, and they write one audit line each with the outcome and the hostname or label, never a helper's answer.
Two more helpers are not ops. `php-versions` (no arguments, one `N.N` or `N.N<TAB>/abs/cli` per line on stdout, sorted by the agent) is run by ping to report `php_versions` and `php_cli`; a server without it, or whose helper fails, reports `[]` and `{}`, and `ensure-website` accepts only a `php` the provider also lists there. `capabilities` (optional, no arguments, one op name per line) narrows `capabilities` to the ops whose helper is there AND are listed; a failing one means none.

### Requests

| Field | Rule |
|---|---|
| `account` | as everywhere |
| `hostname` | a lower case domain name. A helper may accept only the account's own domain or a subdomain of it |
| `docroot` | relative to the home: 1 to 6 segments of `A-Za-z0-9._-`, no segment starting with a dot (so no `..`, `.ssh`, `.conf`), at most 200 characters. The helper also resolves it and refuses anything that leaves the home through a symlink |
| `php` (optional) | `8.3` style; the helper maps it to the installed php-fpm of that version. Left out: no php-fpm pool and no handler |
| `link_root` (optional, boolean) | the deploys switch a symlink that is the PARENT of the document root's last component: with `docroot` `sites/live/current/public` the link point is `sites/live/current` and `public` is a real directory inside each release. Needs `php` and a `docroot` of at least two components (otherwise `invalid_request`). Adds the pool lines such a switch needs behind Apache (`opcache.validate_timestamps=1`, `opcache.revalidate_freq=0`, `opcache.revalidate_path=1`, `realpath_cache_size=0`). Only the directories above the link point (`sites/live`) are created, never the link point or anything below it. A symlink there is accepted. Anything else there is `website_conflict` and left untouched, except an empty directory owned by the account of a website this helper registered earlier with the same `docroot` and `link_root` (what agents before this fix left): that one is removed so the deploys can link it. A directory with content or a file is never removed |
| `label` | `^[a-z][a-z0-9]{0,14}$`; the database and its user are named `<account>_<label>` |

Any other field, a wrong type, or `link_root` without `php` is `invalid_request`, before any helper runs.

### Answers

| Op | Success |
|---|---|
| `ensure-website`, `remove-website`, `remove-database` | `{"v":1,"ok":true,"changed":true\|false}` |
| `ensure-database` | `{"v":1,"ok":true,"created":true,"database":"alice_shop","username":"alice_shop","password":"<40 hex>"}`; when it already existed (and the agent made it) `created` is false and there is no `password` |

Failures are the stable codes of the table below. The helper's exit code is the whole signal: 3 not the account's or not
created by the agent (`site_not_owned`), 4 the vhost serves another document root (`website_conflict`), 5 the php version
is not installed (`php_version_unsupported`), 6 the account is at its database limit (`database_limit`), anything else, a
timeout, a missing or doubled `RESULT` line, or a `RESULT` that fails its schema is `website_failed` or `database_failed`.

| Code | Op | Meaning |
|---|---|---|
| `not_supported` | all | no helper for the op on this server |
| `site_not_owned` | all | the hostname is not the account's domain, a vhost or database of that name exists but the agent did not create it, or a vhost belongs to another account |
| `website_conflict` | ensure-website | a vhost the panel or the server made serves a different document root; it is never rewritten |
| `php_version_unsupported` | ensure-website | that php-fpm version is not installed |
| `website_failed` | website ops | anything else; a configuration test that fails restores every edited file first |
| `database_limit` | ensure-database | the account already has 10 databases the agent made |
| `database_failed` | database ops | anything else; a failed creation drops what it made |

### The helper contract

A helper is called as root with a fixed environment (`PATH` only, no stdin, 50 second limit) and these arguments, all
validated by the agent first and again by the helper:

```
ensure-website  <account> <hostname> <docroot> <php or empty> <link_root 0|1>
remove-website  <account> <hostname>
ensure-database <account> <label>
remove-database <account> <label>
```

It prints progress lines for whoever runs it by hand and exactly one `RESULT {json}` line on stdout. The agent reads only
that line, parses it and checks it against the op's schema (`changed` boolean; for `ensure-database`: `created`,
`database`, `username` equal to `<account>_<label>`, and `password` of 40 lower case hex characters only when `created`).
stderr is discarded. The database password is generated in the helper (`openssl rand -hex 20`), travels to MySQL on
stdin so it is never on a command line, and exists only in that `RESULT` line and the response to the call that created
the database: it is not written to the registry, the audit log or any other log. A lost password means dropping the
database (`remove-database`) and creating it again.

## Generic Linux websites and databases (`providers/generic-linux`, agent 1.6.0+)
The `generic-linux` profile ships the website and database helpers for a plain Linux server with no panel: `ensure-website`,
`remove-website`, `ensure-database`, `remove-database`, `php-versions`, `capabilities`, `detect` and the shared `hp-common.sh`.
`ping` lists a database op only when the server has MySQL or MariaDB (see Databases below). `detect` is for an administrator:
it prints the web server it found, the user it runs as, the virtual host directory, every PHP version with its CLI, and the
database client and server unit.
runs as, the virtual host directory and every PHP version with its CLI.

* **Web server.** The one that is running (`systemctl is-active` of `apache2`, `httpd`, `nginx`). Both or neither running
  means the website ops are refused (`website_failed`, and `ping` lists none) until `web_server = apache` or `nginx` is set
  in `agent.conf`. Layouts: Apache on Debian and Ubuntu (`/etc/apache2/sites-available/hp-<hostname>.conf`, `a2ensite`,
  `a2enmod proxy_fcgi`, `apache2ctl -t`), Apache on RHEL and AlmaLinux (`/etc/httpd/conf.d/hp-<hostname>.conf`,
  `httpd -t`), nginx (`/etc/nginx/conf.d/hp-<hostname>.conf`, `nginx -t`). The web user is `www-data`, `apache` or
  the `user` of `nginx.conf`.
* **PHP-FPM.** Debian and Ubuntu with the sury packages (`/usr/sbin/php-fpmN.N`, `/etc/php/N.N/fpm/pool.d`,
  `phpN.N-fpm`, `/usr/bin/phpN.N`, `/run/php`), RHEL with Remi (`/opt/remi/phpNN/...`, `/etc/opt/remi/phpNN/php-fpm.d`,
  `phpNN-php-fpm`) and the RHEL AppStream (`/usr/sbin/php-fpm`, `/etc/php-fpm.d`, `php-fpm`, `/usr/bin/php`,
  `/run/php-fpm`). A version counts only when its php-fpm binary, pool directory and CLI are all there. `php-versions`
  prints `N.N<TAB>/abs/cli` per version; ping reports them as `php_versions` and `php_cli`, and `ensure-website` answers
  with `php_cli` too.
* **One pool per account and PHP version** (`hp-<account>.conf`, pool `[hp-<account>-<NN>]`, socket
  `hp-<account>-<NN>.sock` owned by the web user, mode 0660). Websites of the account on one version share it; it goes
  when the last one is removed or moved to another version.
* **Document root.** The account home is `<home_root>/<account>` (`home_root` of `agent.conf`, default `/home`). The home gets `o+x`, missing directories are created owned by the account with mode 755. With
  `link_root` only the directories above the link point (the parent of the last component, `current` in `sites/live/current/public`) are created; the link point and what is below it are left to the deployer, and an empty directory an older agent made at the link point is removed (a directory with content or a file there is a `website_conflict`). `remove-website` never removes a document root of a `link_root` website. nginx passes `$realpath_root` as
  `SCRIPT_FILENAME` and `DOCUMENT_ROOT`; behind Apache the pool gets `opcache.validate_timestamps=1`,
  `opcache.revalidate_freq=0`, `opcache.revalidate_path=1` and `realpath_cache_size=0`.
* **Registry.** `/var/lib/hostpanel-ssh-key-agent/<account>/website.<hostname>`. A remove touches only what is there. A
  hostname registered to another account answers `site_not_owned`; a vhost or pool the agent did not write (no
  `hostpanel-ssh-key-agent managed` first line) answers `website_conflict` and is never rewritten.
* **Safe change.** Every edited file is copied first, the web server and php-fpm configuration are tested, and only then
  are they reloaded (`systemctl reload`); a failed test restores the files and answers `website_failed`. Enabled Apache
  modules (`proxy_fcgi`) are left enabled. HTTP only; TLS is left to the server's own certificate handling.
* **SELinux.** While SELinux is enforcing (`getenforce` prints `Enforcing`, the default on RHEL and AlmaLinux),
  `ensure-website` refuses with `website_failed` before it changes anything: the virtual hosts, pools and document roots
  it writes are not labelled for SELinux, so the web server could not read them. Set SELinux to permissive or disabled,
  or serve the site by hand, until labelling is supported. The message is on the helper's stderr for whoever runs it by
  hand; the agent sends only the code.
* **Databases.** Present when a `mariadb` client (else `mysql`) is installed and one of the units `mysql`, `mysqld` or
  `mariadb` is running; otherwise `ping` lists neither database op and the helpers refuse (`database_failed`). The
  helpers act as the database administrator through `/root/.my.cnf` when it exists, else through root's socket
  authentication. The database and its user are `<account>_<label>` (utf8mb4), the user exists for `localhost` and
  `127.0.0.1` only, at most 10 per account. The 40 hex password is generated in the helper and returned only by the call
  that creates the database (a repeat answers `created` false with none); it is never stored or logged. The registry
  entry `database.<label>` is written before the database is created, and `remove-database` drops only a database with
  an entry (any other answers `site_not_owned`). A failed creation drops what it made and forgets the entry.
* **Uninstalling the agent** removes the helpers but keeps `/var/lib/hostpanel-ssh-key-agent/`, so a reinstall still knows
  what the agent created; the websites and databases themselves stay until removed through the ops or by hand.

## Lifecycle

| Task | Command (as root on the server, in the unpacked bundle) |
|---|---|
| Install / reinstall | the command HostPanel shows (or `./install.sh --provider P --binding ID "<key>"`) |
| Preview | add `--dry-run` |
| Upgrade | run the current installer command again; prints `Agent <old> -> <new>`, keeps `agent.conf`, updates the binding, and appends to its `[agent]` section every key the profile defines that the file lacks (e.g. `jail_sections`, which agent 1.9.0 no longer defaults), under a comment with the agent version and date, printing the keys added. Values already in the file are never changed, so admin overrides win; a second run adds nothing |
| Diagnose | `./install.sh --check`: user, lock, agent owner/mode, sudoers, forced-command key, config (warns when it lacks a key its profile defines), self-test, host key |
| Remove / roll back | `./uninstall.sh [--dry-run] [--purge]`: management key first, then sudoers, user and agent; config kept unless `--purge`; audit log always kept |

Neither script touches sshd, the firewall, any VPN, Jailkit or customers' keys. **Before
uninstalling, revoke the server's managed keys from HostPanel**
(`POST /api/admin/servers/{id}/ssh-keys/revoke-all`); keys left behind keep working until removed
by hand: list them with `grep -l 'hostpanel:' /home/*/.ssh/authorized_keys`.

## What happens to keys over a service's life

Every key is pinned to the server and account it was issued on. Removals always go there, by the
key's own tag, so they can never touch a key HostPanel did not write, not even on a server whose
account has since been reused.

| Event | Keys on the server | In HostPanel |
|---|---|---|
| Service suspended in HostPanel | Taken off the server (control panels suspend by locking the password, which does not stop a key from logging in); a key the server does not confirm removed stays installed and is logged for staff | `Suspended`; put back under the same id on unsuspension, `InstallFailed` if that is not confirmed |
| Account suspended in the panel only | **Stay and keep logging in**: the password lock does not stop keys. Suspend through HostPanel | Unchanged |
| Service terminated | Revoked automatically on their server | `Revoked`; if the server did not confirm, `RevokeFailed` with the reason, visible to staff |
| Service moved to another server | Stay on the old server until revoked | Listed as from the previous server; the customer (or revoke-all on the old server) removes them there; nothing is ever sent to the new server for them |
| SSH key management switched off on the server | Stay | Customer can no longer add, but can still revoke |
| Agent uninstalled | Stay unless revoke-all ran first | Revokes fail (`RevokeFailed`) until reinstalled |
| Identity rotated | Unaffected | Customer access off until the installer runs with the new key |

## Tests

```bash
python3 -m unittest discover -s backend/agent/ssh-key-agent/tests
```

They run unprivileged against a temporary home directory (no root, no real accounts).
`tests/test_ops.py` runs the agent side of the website and database ops against stand-in helpers and checks the golden vectors in `tests/contract/*.json`
(one file per op: request, what the helper printed, and the response the agent must give), which the HostPanel adapter
tests reuse as fixtures.
`tests/test_generic_linux.py` runs the generic-linux helpers the same way over a matrix of servers (Apache on Debian,
Apache on RHEL with Remi, nginx on RHEL with the AppStream php, nginx on Debian) with fake `systemctl`, `apache2ctl`,
`httpd`, `nginx`, `a2ensite`, `a2dissite`, `a2enmod`, `php-fpm*` and `php`: idempotent ensure, `link_root` per server, one or
several php versions, the registry, restore after a failed test, an ambiguous web server and the `php_cli` map.
It also covers `jail-extras` (the tools, the PHP CLI directories, the CA bundle, the union and the private key check over
it) and the SELinux refusal; `tests/test_agent.py` covers the union in the agent, the empty `jail_sections` refusal and the
`--check-config` warnings.
