#!/usr/bin/env bash
#
# The Azure-specific pieces the target-azure actions share. Runs in a GitHub Actions
# job that's signed in to Azure (azure/login), with RG, APP, and SQL_SERVER set
# from the production environment's secrets.
#
#   azure.sh open-firewall       let this runner reach the database
#   azure.sh close-firewall      remove that rule again (safe to run when there's none)
#   azure.sh connection-string   read the app's connection string into $RUNNER_TEMP/conn
#
# The connection string, its password, and the runner's IP address are masked in
# the logs before anything could print them.

set -euo pipefail

: "${RG:?RG is not set}" "${APP:?APP is not set}" "${SQL_SERVER:?SQL_SERVER is not set}"
RULE="github-release-${GITHUB_RUN_ID:?not in GitHub Actions}"
CONN_FILE="${RUNNER_TEMP:?not in GitHub Actions}/conn"

case "${1:-}" in
  open-firewall)
    ip="$(curl -fsS --max-time 10 https://api.ipify.org)" || { echo "::error::Couldn't find the runner's IP address."; exit 1; }
    echo "::add-mask::$ip"
    az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n "$RULE" \
      --start-ip-address "$ip" --end-ip-address "$ip" --output none
    echo "Opened the database firewall for this runner (rule $RULE; removed at the end of the job)"
    ;;
  close-firewall)
    if az sql server firewall-rule show -g "$RG" -s "$SQL_SERVER" -n "$RULE" --output none 2>/dev/null; then
      az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n "$RULE" --output none \
        || { echo "::error::Couldn't remove the firewall rule $RULE. Remove it in the portal (SQL server → Security → Networking)."; exit 1; }
      echo "Removed the firewall rule $RULE"
    fi
    rm -f "$CONN_FILE"
    ;;
  connection-string)
    conn="$(az webapp config connection-string list -g "$RG" -n "$APP" \
      --query "[?name=='ResearchOutlineContext'].value | [0]" -o tsv)"
    [ -n "$conn" ] || { echo "::error::Couldn't read the ResearchOutlineContext connection string from the web app."; exit 1; }
    echo "::add-mask::$conn"
    password="$(printf '%s' "$conn" | sed -n 's/.*[Pp]assword=\([^;]*\).*/\1/p')"
    [ -n "$password" ] && echo "::add-mask::$password"
    (umask 077 && printf '%s' "$conn" >"$CONN_FILE")
    ;;
  *)
    echo "azure.sh: open-firewall, close-firewall, or connection-string" >&2; exit 1 ;;
esac
