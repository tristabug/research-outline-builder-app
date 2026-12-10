#!/usr/bin/env bash
#
# Waits for a freshly deployed app to answer, then checks it:
#   1. /health answers 200: the app is running
#   2. /health/ready answers 200, when a key is given: the app reaches its database
#   3. the Log in page answers 200: pages draw
#
#   scripts/lib/smoke-test.sh <app url> [<health/ready key>]
#
# The first request after a deploy can take a minute or two (the app starts cold),
# so it tries /health for up to about 3 minutes. /health/ready can take another
# two while a paused database resumes. A version from before the health
# endpoints (v1.1 and earlier, e.g. when redeploying one) answers 404 on /health:
# then only the Log in page is checked.
#
# The key is read from the second argument or HEALTH_READY_KEY; it's never printed.
# Used by scripts/release.sh and .github/workflows/release.yml.

set -euo pipefail

URL="${1:?Give the URL of the app, e.g. https://example.azurewebsites.net}"
URL="${URL%/}"
KEY="${2:-${HEALTH_READY_KEY:-}}"

status() { curl -s -o /dev/null -w '%{http_code}' --max-time "$1" "${@:2}" || true; }

echo "Waiting for $URL/health (up to about 3 minutes)..."
code=""
for _ in $(seq 1 18); do
  code="$(status 30 "$URL/health")"
  case "$code" in 200|404) break ;; esac
  sleep 10
done

if [ "$code" = "404" ]; then
  echo "  /health isn't there (a version from before the health endpoints): checking the Log in page only"
elif [ "$code" = "200" ]; then
  echo "  ✓ /health: the app is running"
  if [ -n "$KEY" ]; then
    echo "Checking /health/ready (if the database was paused, this waits while it resumes)..."
    code="$(status 180 -H "X-Health-Key: $KEY" "$URL/health/ready")"
    case "$code" in
      200) echo "  ✓ /health/ready: the app reaches its database" ;;
      404) echo "  ✗ /health/ready answered 404: the key doesn't match the app's HealthChecks__ReadyKey setting" >&2; exit 1 ;;
      *)   echo "  ✗ /health/ready answered ${code:-nothing}: the app can't reach its database" >&2; exit 1 ;;
    esac
  else
    echo "  (no key given: not checking /health/ready)"
  fi
else
  echo "  ✗ /health answered ${code:-nothing} after about 3 minutes: the app isn't running" >&2
  exit 1
fi

code="$(status 60 "$URL/identity/account/login")"
[ "$code" = "200" ] || { echo "  ✗ The Log in page answered ${code:-nothing}, not 200" >&2; exit 1; }
echo "  ✓ The Log in page answers"
