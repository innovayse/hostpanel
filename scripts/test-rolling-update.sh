#!/usr/bin/env sh
#
# Tests scripts/rolling-update.sh against a fake docker that keeps the containers of one service in files:
#   - a service on an old image gets a new container next to the old one, and the old one is stopped and removed
#     only after the new one is healthy;
#   - a new container that turns unhealthy, stops, or is not healthy in time is removed and the old one is left;
#   - a service already on its image and configuration is left alone, one with no container is started;
#   - a service without a healthcheck, with a container_name or with a published port is refused before anything
#     starts; bad arguments exit 2.
#
# Usage: sh scripts/test-rolling-update.sh

set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "${WORK:?}"' EXIT

FAILURES=0

# Records one check. $1 description, $2 expected output, $3 actual output.
expect() {
  if [ "$2" = "$3" ]; then
    printf 'ok    %s\n' "$1"
  else
    printf 'FAIL  %s (expected "%s", got "%s")\n' "$1" "$2" "$3"
    FAILURES=$((FAILURES + 1))
  fi
}

# The fake docker. State in $WORK/state:
#   config          what `docker compose config <svc>` prints
#   hash            the config hash compose gives the service now
#   image-id        the id of the image the service's tag points at now
#   running         the ids of the running containers of the service, one per line
#   <id>.image      the image id a container was created from
#   <id>.hash       the config hash a container was created with
#   new-health      the health every new container reports: healthy, unhealthy, starting or exited
# Every call is appended to $WORK/calls.
mkdir -p "$WORK/bin"
cat > "$WORK/bin/docker" <<'FAKE'
#!/usr/bin/env sh
S="$STATE"
echo "docker $*" >> "$S/../calls"
case "$1 $2" in
  "compose config")
    if [ "$3" = "--hash" ]; then echo "$4 $(cat "$S/hash")"; else cat "$S/config"; fi
    ;;
  "compose ps")
    cat "$S/running"
    ;;
  "compose up")
    n=$(( $(cat "$S/counter" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$S/counter"
    id="new$n"
    echo "$id" >> "$S/running"
    cat "$S/image-id" > "$S/$id.image"
    cat "$S/hash" > "$S/$id.hash"
    ;;
  "image inspect")
    cat "$S/image-id"
    ;;
  "inspect --format")
    id="$4"
    grep -qx "$id" "$S/running" || exit 1
    case "$3" in
      *State.Status*)
        case "$id" in
          new*) case "$(cat "$S/new-health")" in exited) echo "exited none" ;; *) echo "running $(cat "$S/new-health")" ;; esac ;;
          *) echo "running healthy" ;;
        esac
        ;;
      *) echo "$(cat "$S/$id.image") $(cat "$S/$id.hash")" ;;
    esac
    ;;
  "stop "*|"logs "*)
    ;;
  "rm "*)
    shift
    for id in "$@"; do
      [ "$id" = "-f" ] && continue
      grep -vx "$id" "$S/running" > "$S/running.tmp"; mv "$S/running.tmp" "$S/running"
    done
    ;;
esac
exit 0
FAKE
# Records the waits instead of waiting, so a test can see the drain before the old container stops.
printf '#!/usr/bin/env sh\necho "sleep $*" >> "%s/calls"\nexit 0\n' "$WORK" > "$WORK/bin/sleep"
chmod +x "$WORK/bin/docker" "$WORK/bin/sleep"

# Prepares the fake service hostpanel-api. $1 the extra config lines of the service (default: a healthcheck),
# $2 the running containers (default: old1 on image sha:old), $3 the health of a new container (default healthy).
prepare() {
  rm -rf "$WORK/state" "$WORK/calls"
  mkdir -p "$WORK/state"
  : > "$WORK/calls"
  printf 'name: hostpanel\nservices:\n  hostpanel-api:\n    image: registry/api:new\n%s\n  hostpanel-db:\n    container_name: hostpanel-db\n' \
    "${1-    healthcheck:
      test:
        - CMD
        - wget
      interval: 30s}" > "$WORK/state/config"
  echo "hash-new" > "$WORK/state/hash"
  echo "sha:new" > "$WORK/state/image-id"
  printf '%s\n' "${2-old1}" | sed '/^$/d' > "$WORK/state/running"
  for id in $(cat "$WORK/state/running"); do
    echo "sha:old" > "$WORK/state/$id.image"
    echo "hash-old" > "$WORK/state/$id.hash"
  done
  echo "${3:-healthy}" > "$WORK/state/new-health"
}

# Runs the script with the arguments given. Prints its exit status; the output is in $WORK/out.
run() {
  PATH="$WORK/bin:$PATH" STATE="$WORK/state" ROLLOUT_POLL_SECONDS=0 sh "$ROOT/scripts/rolling-update.sh" "$@" >"$WORK/out" 2>&1
  echo $?
}

running() {
  tr '\n' ' ' < "$WORK/state/running" | sed 's/ $//'
}

calls_matching() {
  grep -c -E -e "$1" "$WORK/calls" || true
}

# Prints the line number of the first call matching $1, 0 when there is none.
line_of() {
  grep -n -E -e "$1" "$WORK/calls" | head -1 | cut -d: -f1 | grep . || echo 0
}

output_has() {
  case "$(cat "$WORK/out")" in *"$1"*) echo yes ;; *) echo no ;; esac
}

# ── a new version rolls without a gap ─────────────────────────────────────────────────────────────
prepare
expect "a service on an old image rolls" "0" "$(run hostpanel-api)"
expect "the new container is started next to the old one" "1" "$(calls_matching 'compose up -d --no-deps --no-build --no-recreate --scale hostpanel-api=2 hostpanel-api')"
expect "only the new container runs afterwards" "new1" "$(running)"
expect "the old container is stopped" "1" "$(calls_matching '^docker stop old1$')"
expect "the old container is stopped only after the new one was seen healthy" "yes" \
  "$([ "$(line_of 'inspect .*new1')" -gt 0 ] && [ "$(line_of 'inspect .*new1')" -lt "$(line_of '^docker stop old1')" ] && echo yes || echo no)"
expect "both versions serve for the drain time before the old one stops" "yes"   "$([ "$(line_of '^sleep 10$')" -gt "$(line_of 'inspect .*new1')" ] && [ "$(line_of '^sleep 10$')" -lt "$(line_of '^docker stop old1')" ] && echo yes || echo no)"
expect "the old container is removed after it stopped" "yes" \
  "$([ "$(line_of '^docker stop old1')" -lt "$(line_of '^docker rm old1')" ] && echo yes || echo no)"

prepare "    healthcheck:
      test:
        - CMD
      interval: 30s" "old1
old2"
expect "two running containers roll to a third" "0" "$(run hostpanel-api)"
expect "the scale counts the running containers" "1" "$(calls_matching '--scale hostpanel-api=3 ')"
expect "both old containers are stopped" "2" "$(calls_matching '^docker stop old')"

# ── a new container that does not serve is taken away again ──────────────────────────────────────
for health in unhealthy exited; do
  prepare "    healthcheck:
      test:
        - CMD
      interval: 30s" old1 "$health"
  expect "a new container that is $health fails the rollout" "1" "$(run hostpanel-api)"
  expect "a new container that is $health is removed" "1" "$(calls_matching '^docker rm -f new1$')"
  expect "the old container keeps running when the new one is $health" "old1" "$(running)"
  expect "the old container is not stopped when the new one is $health" "0" "$(calls_matching '^docker stop')"
  expect "the logs of a new container that is $health are shown" "1" "$(calls_matching '^docker logs --tail 80 new1$')"
done

prepare "    healthcheck:
      test:
        - CMD
      interval: 30s" old1 starting
expect "a new container never healthy in time fails the rollout" "1" "$(run --timeout 0 hostpanel-api)"
expect "a new container never healthy in time is removed" "old1" "$(running)"
expect "the timeout is named" "yes" "$(output_has "not healthy within 0 seconds")"

# ── nothing to do, or nothing running ────────────────────────────────────────────────────────────
prepare
echo "sha:new" > "$WORK/state/old1.image"
echo "hash-new" > "$WORK/state/old1.hash"
expect "a service on its current image and configuration succeeds" "0" "$(run hostpanel-api)"
expect "a service on its current image and configuration starts nothing" "0" "$(calls_matching 'compose up|^docker stop')"

prepare
echo "sha:new" > "$WORK/state/old1.image"
expect "a changed configuration on the same image rolls" "0" "$(run hostpanel-api)"
expect "a changed configuration on the same image replaces the container" "new1" "$(running)"

prepare "    healthcheck:
      test:
        - CMD
      interval: 30s" ""
expect "a service with no container is started" "0" "$(run hostpanel-api)"
expect "a service with no container is started once" "1" "$(calls_matching '--scale hostpanel-api=1 ')"
expect "a service with no container runs afterwards" "new1" "$(running)"

# ── services that cannot run twice are refused before anything starts ───────────────────────────
prepare "    container_name: hostpanel-api
    healthcheck:
      test:
        - CMD"
expect "a service with a container_name is refused" "1" "$(run hostpanel-api)"
expect "a service with a container_name starts nothing" "0" "$(calls_matching 'compose up|^docker stop')"
expect "the container_name is named" "yes" "$(output_has "fixed container_name")"

prepare "    ports:
      - 80:80
    healthcheck:
      test:
        - CMD"
expect "a service with a published port is refused" "1" "$(run hostpanel-api)"
expect "a service with a published port starts nothing" "0" "$(calls_matching 'compose up|^docker stop')"

prepare "    restart: unless-stopped"
expect "a service without a healthcheck is refused" "1" "$(run hostpanel-api)"
expect "a service without a healthcheck starts nothing" "0" "$(calls_matching 'compose up|^docker stop')"

prepare "    healthcheck:
      disable: true
      test:
        - NONE"
expect "a service with its healthcheck disabled is refused" "1" "$(run hostpanel-api)"

# The container_name of another service in the config does not count against this one.
prepare
expect "another service's container_name does not refuse this one" "0" "$(run hostpanel-api)"

# ── arguments ────────────────────────────────────────────────────────────────────────────────────
prepare
expect "no service is a usage error" "2" "$(run)"
expect "a timeout that is not a number is a usage error" "2" "$(run --timeout soon hostpanel-api)"
expect "an unknown option is a usage error" "2" "$(run --fast hostpanel-api)"
expect "a usage error starts nothing" "0" "$(calls_matching 'compose up')"

if [ "$FAILURES" -ne 0 ]; then
  printf '%s check(s) failed\n' "$FAILURES"
  exit 1
fi
