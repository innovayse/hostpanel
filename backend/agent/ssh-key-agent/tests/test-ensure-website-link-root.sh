#!/usr/bin/env bash
# Tests the link_root contract of the generic-linux ensure-website helper: the link point (the parent of the docroot's
# last component, `current` in sites/live/current/public) is never created; an empty directory there left by an older
# helper heals to absent; a directory with content or a file there is a conflict (exit 4) and untouched; a symlink
# there is accepted and a second run changes nothing. Runs the real helper against a stand-in server tree (HP_ROOT)
# with fake tools; needs no root and changes nothing outside a temporary directory. Run by scripts/run-agent-tests.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
helper="$here/../providers/generic-linux/ensure-website"
remover="$here/../providers/generic-linux/remove-website"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0
check() { if eval "$2"; then echo "ok: $1"; else echo "FAIL: $1"; failures=$((failures + 1)); fi; }

# A Debian server with nginx and php 8.3, and the account alice.
export HP_ROOT="$work/root"
home="$HP_ROOT/home/alice"
mkdir -p "$home" "$HP_ROOT/usr/bin" "$HP_ROOT/usr/sbin" "$HP_ROOT/etc/nginx/conf.d" "$HP_ROOT/etc/php/8.3/fpm/pool.d" "$HP_ROOT/active" "$HP_ROOT/tmp"
chmod 1777 "$HP_ROOT/tmp"
touch "$HP_ROOT/active/nginx"
printf 'user www-data;\n' > "$HP_ROOT/etc/nginx/nginx.conf"
printf '#!/bin/sh\ncase "$1" in is-active) [ -e "$HP_ROOT/active/$3" ] ;; esac\n' > "$HP_ROOT/usr/bin/systemctl"
printf '#!/bin/sh\nexit 0\n' > "$HP_ROOT/usr/bin/chown"
for tool in usr/sbin/nginx usr/sbin/php-fpm8.3 usr/bin/php8.3; do
  printf '#!/bin/sh\nexit 0\n' > "$HP_ROOT/$tool"
done
chmod 755 "$HP_ROOT"/usr/bin/* "$HP_ROOT"/usr/sbin/*

# ensure <docroot> <link_root>: runs the helper; sets status and output.
ensure() {
  status=0
  output="$(bash "$helper" alice app.example.com "$1" 8.3 "$2" 2>&1)" || status=$?
}
changed() { [[ "$output" == *'"changed":true'* ]]; }
unchanged() { [[ "$output" == *'"changed":false'* ]]; }
docroot="sites/live/current/public"
point="$home/sites/live/current"

ensure "$docroot" 1
check "link_root: a fresh run succeeds" '[ "$status" -eq 0 ] && changed'
check "link_root: the directories above the link point are made" '[ -d "$home/sites/live" ]'
check "link_root: the link point is not created" '[ ! -e "$point" ] && [ ! -L "$point" ]'
check "link_root: the registry records no created document root" 'grep -qx "docroot_created=0" "$HP_ROOT/var/lib/hostpanel-ssh-key-agent/alice/website.app.example.com"'

mkdir "$point"
ensure "$docroot" 1
check "an empty directory left at the link point heals to absent" '[ "$status" -eq 0 ] && changed && [ ! -e "$point" ] && [ ! -L "$point" ]'

ln -s releases/20260101 "$point"
ensure "$docroot" 1
check "an existing symlink at the link point is accepted" '[ "$status" -eq 0 ] && [ -L "$point" ]'
ensure "$docroot" 1
check "a second run with the symlink changes nothing" '[ "$status" -eq 0 ] && unchanged && [ "$(readlink "$point")" = releases/20260101 ]'

rm "$point"
mkdir -p "$point/public"
echo customer > "$point/public/index.php"
ensure "$docroot" 1
check "a directory with content at the link point is a conflict, untouched" '[ "$status" -eq 4 ] && [ -f "$point/public/index.php" ]'

rm -r "$point"
echo data > "$point"
ensure "$docroot" 1
check "a file at the link point is a conflict, untouched" '[ "$status" -eq 4 ] && [ "$(cat "$point")" = data ]'
rm "$point"

mkdir "$point"
rm "$HP_ROOT/var/lib/hostpanel-ssh-key-agent/alice/website.app.example.com"
ensure "$docroot" 1
check "an empty directory of a site this helper never registered is a conflict" '[ "$status" -eq 4 ] && [ -d "$point" ]'
rmdir "$point"

ensure "public" 1
check "link_root needs a docroot of two components" '[ "$status" -eq 2 ]'

ensure "$docroot" 1
mkdir -p "$home/sites/live/releases/20260101/public"
ln -s releases/20260101 "$point"
check "remove-website leaves the deployer's link and release alone" \
  'bash "$remover" alice app.example.com >/dev/null 2>&1 && [ -L "$point" ] && [ -d "$home/sites/live/releases/20260101/public" ]'

ensure "sites/plain" 0
check "without link_root the docroot is still created" '[ "$status" -eq 0 ] && [ -d "$home/sites/plain" ]'

[ "$failures" -eq 0 ] || { echo "$failures failed"; exit 1; }
