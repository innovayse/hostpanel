#!/usr/bin/env sh
#
# Replaces the containers of compose services without a gap: for each service in turn, a container of the new
# version is started next to the running one, the old one is stopped only once the new one reports healthy, and
# a new container that never becomes healthy is removed again with the old one left serving.
#
# `docker compose up -d` recreates a container in place: the old one is stopped first, so the service has no
# container at all until the new one has started, and a proxy in front answers 502 or 504 meanwhile. Here both
# run side by side for a moment and answer under the same service name, which Docker's DNS returns for each of
# them; a proxy that resolves the name again and retries a refused connection (docker/nginx, docker/caddy, see
# docs/en/operators/upgrade.md) never sees the service missing.
#
# Requirements, checked before anything is started:
#   - each service has a healthcheck, the only proof that the new container serves;
#   - no fixed container_name (two containers cannot share one) and no published host port.
#
# A service whose running container already has the image and configuration compose would give it now is left
# alone, so running this twice restarts nothing. A service with no running container is started.
#
# Database migrations: the new API applies them on startup while the old one still serves, so a migration must
# keep the schema usable by the previous release (expand first, remove what the old code reads in a later
# release). docs/en/developers/backend.md, Migrations.
#
# Usage:
#   scripts/rolling-update.sh [--timeout <seconds>] <service>...
#
# The compose file and project are chosen the usual way (COMPOSE_FILE, COMPOSE_PROJECT_NAME, the current
# folder). --timeout is how long each new container gets to become healthy, 300 seconds by default
# (ROLLOUT_HEALTH_TIMEOUT); ROLLOUT_DRAIN_SECONDS (10 by default) is how long the old container keeps serving
# after the new one is healthy. Exit status: 0 every service rolled, 1 a service failed (the ones before it stay
# rolled, the failed one and those after it are left as they were), 2 usage.

set -eu

timeout="${ROLLOUT_HEALTH_TIMEOUT:-300}"
# Seconds between two looks at the health of a new container. The tests set it to 0.
interval="${ROLLOUT_POLL_SECONDS:-2}"
# Seconds both versions serve side by side before the old one is stopped. A proxy that resolves the service name
# keeps the answer for a while (docker/nginx 5 s, a host edge with `resolver ... valid=5s` as long), so the old
# container stays until every proxy has looked the name up again and sends new connections to the new one.
drain="${ROLLOUT_DRAIN_SECONDS:-10}"

usage() {
  echo "Usage: $0 [--timeout <seconds>] <service>..." >&2
  exit 2
}

while [ $# -gt 0 ]; do
  case "$1" in
    --timeout)
      [ $# -ge 2 ] || usage
      timeout="$2"
      shift 2
      ;;
    --) shift; break ;;
    -*) usage ;;
    *) break ;;
  esac
done
[ $# -gt 0 ] || usage

case "$timeout" in
  ''|*[!0-9]*)
    echo "The timeout must be a whole number of seconds, got '$timeout'." >&2
    exit 2
    ;;
esac

# Prints the value of the key $2 (image, container_name) of the service $1 as `docker compose config` resolves it,
# nothing when the service has no such key.
service_key() {
  docker compose config "$1" | awk -v svc="  $1:" -v key="    $2:" '
    $0 == svc { inside = 1; next }
    inside && /^  [^ ]/ { exit }
    inside && index($0, key) == 1 { v = substr($0, length(key) + 1); sub(/^[ ]*/, "", v); gsub(/["'\'']/, "", v); print v; exit }
  '
}

# Prints yes when the service $1 has a healthcheck that is not disabled.
has_healthcheck() {
  docker compose config "$1" | awk -v svc="  $1:" '
    $0 == svc { inside = 1; next }
    inside && /^  [^ ]/ { exit }
    inside && /^    healthcheck:/ { hc = 1; next }
    hc && /^    [^ ]/ { exit }
    hc && /^      disable: true/ { disabled = 1 }
    hc && /^      test:/ { test = 1 }
    END { print (hc && test && !disabled) ? "yes" : "no" }
  '
}

# Prints yes when the service $1 publishes a port on the host.
publishes_port() {
  docker compose config "$1" | awk -v svc="  $1:" '
    $0 == svc { inside = 1; next }
    inside && /^  [^ ]/ { exit }
    inside && /^    ports:/ { found = 1 }
    END { print found ? "yes" : "no" }
  '
}

# Prints the health of the container $1: healthy, unhealthy, starting, or gone when it stopped or vanished.
health_of() {
  state="$(docker inspect --format '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$1" 2>/dev/null)" || { echo gone; return; }
  case "$state" in
    running\ healthy) echo healthy ;;
    running\ unhealthy) echo unhealthy ;;
    running\ *) echo starting ;;
    *) echo gone ;;
  esac
}

# Waits until the container $1 is healthy. Fails when it turns unhealthy, stops, or is not healthy in time.
wait_healthy() {
  deadline=$(( $(date +%s) + timeout ))
  while :; do
    health="$(health_of "$1")"
    case "$health" in
      healthy) return 0 ;;
      unhealthy|gone) echo "ERROR: the new container ${1} is ${health}." >&2; return 1 ;;
    esac
    if [ "$(date +%s)" -ge "$deadline" ]; then
      echo "ERROR: the new container ${1} was not healthy within ${timeout} seconds." >&2
      return 1
    fi
    sleep "$interval"
  done
}

# Prints the ids of the running containers of the service $1, one per line.
running_of() {
  docker compose ps -q "$1"
}

# Prints yes when every container given after the service $1 runs the image and the configuration compose
# would give the service now.
up_to_date() {
  svc="$1"
  shift
  want_image="$(docker image inspect --format '{{.Id}}' "$(service_key "$svc" image)" 2>/dev/null)" || { echo no; return; }
  want_hash="$(docker compose config --hash "$svc" | awk '{ print $2 }')"
  for cid in "$@"; do
    have="$(docker inspect --format '{{.Image}} {{index .Config.Labels "com.docker.compose.config-hash"}}' "$cid")"
    [ "$have" = "$want_image $want_hash" ] || { echo no; return; }
  done
  echo yes
}

# Rolls the service $1.
roll() {
  svc="$1"

  if [ "$(has_healthcheck "$svc")" != yes ]; then
    echo "ERROR: $svc has no healthcheck, so a new container could never be shown to serve before the old one stops." >&2
    return 1
  fi
  if [ -n "$(service_key "$svc" container_name)" ]; then
    echo "ERROR: $svc has a fixed container_name, so a second container cannot run beside the first." >&2
    return 1
  fi
  if [ "$(publishes_port "$svc")" = yes ]; then
    echo "ERROR: $svc publishes a host port, which two containers cannot share." >&2
    return 1
  fi

  old="$(running_of "$svc")"
  count=0
  for cid in $old; do count=$((count + 1)); done

  # shellcheck disable=SC2086 # the ids are words without spaces
  if [ "$count" -gt 0 ] && [ "$(up_to_date "$svc" $old)" = yes ]; then
    echo "$svc already runs its current image and configuration; left alone."
    return 0
  fi

  echo "Starting a new $svc container next to the $count running one(s)."
  docker compose up -d --no-deps --no-build --no-recreate --scale "$svc=$((count + 1))" "$svc"

  new=""
  for cid in $(running_of "$svc"); do
    case " $(echo $old) " in
      *" $cid "*) ;;
      *) new="$new $cid" ;;
    esac
  done
  new="${new# }"
  if [ -z "$new" ]; then
    echo "ERROR: no new $svc container was started." >&2
    return 1
  fi

  for cid in $new; do
    if ! wait_healthy "$cid"; then
      echo "──── last 80 log lines of the new $svc container ────" >&2
      docker logs --tail 80 "$cid" >&2 2>&1 || true
      echo "Removing the new $svc container(s); the running one(s) keep serving." >&2
      # shellcheck disable=SC2086
      docker rm -f $new >/dev/null || true
      return 1
    fi
  done

  # The old containers stop with the grace period their service sets (stop_grace_period), so the requests they
  # are serving finish; a container that stopped accepting refuses new connections, which the proxy retries on
  # the new one.
  if [ -n "$old" ] && [ "$drain" -gt 0 ]; then
    echo "Waiting ${drain}s for proxies to resolve $svc to the new container."
    sleep "$drain"
  fi
  for cid in $old; do
    echo "Stopping the old $svc container ${cid}."
    docker stop "$cid" >/dev/null
    docker rm "$cid" >/dev/null
  done
  echo "$svc rolled to container(s) $new."
}

for svc in "$@"; do
  roll "$svc" || exit 1
done
