#!/usr/bin/env bash
# Tests the agent.conf upgrade of install.sh: an existing agent.conf gets every [agent] key the profile defines and
# it lacks, keeps every value it has, and a second run adds nothing. Sources install.sh for its functions only; needs
# no root and changes nothing outside a temporary directory. Run by scripts/run-agent-tests.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
# shellcheck source=../install.sh
. "$here/../install.sh"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0
check() { if eval "$2"; then echo "ok: $1"; else echo "FAIL: $1"; failures=$((failures + 1)); fi; }

profile="$work/generic-linux.conf"
cat > "$profile" <<'CONF'
# profile
[agent]
provider = generic-linux
binding =
jail_enrol = false
jail_sections = basicshell,extendedshell,editors,netutils,terminfo
jail_shell = /bin/bash
CONF

conf="$work/agent.conf"
cat > "$conf" <<'CONF'
[agent]
provider = generic-linux
binding = 11111111-2222-3333-4444-555555555555
jail_enrol = true
jail_shell = /bin/sh
CONF
chmod 0640 "$conf"
mode="$(stat -c %a "$conf")"

out="$(add_missing_profile_keys "$profile" "$conf" 1.9.0)"
check "reports the added key" '[[ "$out" == *"jail_sections"* && "$out" != *"jail_shell"* ]]'
check "missing jail_sections is added" 'grep -qx "jail_sections = basicshell,extendedshell,editors,netutils,terminfo" "$conf"'
check "the addition is commented" 'grep -q "^# Added by install.sh (agent 1.9.0, .*) from profile generic-linux.conf" "$conf"'
check "existing jail_enrol is untouched" 'grep -qx "jail_enrol = true" "$conf"'
check "existing jail_shell is untouched" 'grep -qx "jail_shell = /bin/sh" "$conf" && [[ "$(grep -c "^jail_shell" "$conf")" == 1 ]]'
check "existing binding is untouched" 'grep -qx "binding = 11111111-2222-3333-4444-555555555555" "$conf"'
check "the file mode is kept" '[[ "$(stat -c %a "$conf")" == "$mode" ]]'

before="$(cat "$conf")"
out="$(add_missing_profile_keys "$profile" "$conf" 1.9.0)"
check "a second run adds nothing" '[[ -z "$out" && "$(cat "$conf")" == "$before" ]]'

# A key goes into the [agent] section even when another section follows it.
printf '[agent]\nprovider = generic-linux\n\n[other]\nx = 1\n' > "$conf"
add_missing_profile_keys "$profile" "$conf" 1.9.0 >/dev/null
check "keys land in [agent], before the next section" \
  '[[ "$(awk "/^\[other\]/{o=1} /^jail_sections/{print o+0}" "$conf")" == 0 ]]'

dry="$(add_missing_profile_keys "$profile" "$work/generic-linux.conf" 1.9.0 1)"
check "a profile compared with itself lacks nothing" '[[ -z "$dry" ]]'

[[ $failures -eq 0 ]] || { echo "$failures install config test(s) failed"; exit 1; }
