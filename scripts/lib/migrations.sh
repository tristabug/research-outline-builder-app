#!/usr/bin/env bash
#
# Checks and applies a release's EF Core migrations on a database, or writes the
# SQL that undoes them.
#
#   scripts/lib/migrations.sh check    "<migration ids>"   # what's pending must be exactly these
#   scripts/lib/migrations.sh apply    "<migration ids>"   # check, apply, then check none are left
#   scripts/lib/migrations.sh rollback "<migration ids>" <file>   # SQL that undoes them
#
# The ids come from scripts/lib/detect-migrations.sh. check and apply read the
# connection string from CONN and never print it. rollback needs no database.
# The project must already be built in Release (they run dotnet ef with --no-build).
#
# check exits 0 when exactly those are pending, 10 when none are (already
# applied, e.g. a run that's being repeated), and 1 for anything else, without
# changing anything.
# Used by scripts/release.sh and .github/actions/target-*/migrate.

set -euo pipefail

ACTION="${1:?check, apply, or rollback}"
EXPECTED="$(printf '%s\n' ${2:?Give the migration ids} | sort)"
PROJECT="src/ResearchOutlineBuilder"
EF=(dotnet ef --project "$PROJECT" --configuration Release --no-build)

pending() {
  local list
  # an error here would otherwise look like "nothing pending"
  list="$("${EF[@]}" migrations list --connection "$CONN" --prefix-output 2>&1)" \
    || { printf '%s\n' "$list" | grep -v -i -e password -e 'connection' | tail -20 >&2
         echo "migrations: couldn't list the database's migrations" >&2; return 1; }
  printf '%s\n' "$list" | sed -n 's/^data: *\(.*\) (Pending)$/\1/p' | sort
}

check() {
  local now
  now="$(pending)" || return 1
  if [ -z "$now" ]; then
    echo "None are pending: they're already applied."
    return 10
  fi
  if [ "$now" != "$EXPECTED" ]; then
    echo "Pending on the database:"; printf '  %s\n' $now
    echo "This release adds:"; printf '  %s\n' $EXPECTED
    echo "migrations: those don't match, so nothing was applied. Check the database before going on." >&2
    return 1
  fi
  echo "Exactly this release's migrations are pending:"; printf '  %s\n' $now
}

case "$ACTION" in
  check)
    : "${CONN:?Set CONN to the connection string of the database}"
    check
    ;;
  apply)
    : "${CONN:?Set CONN to the connection string of the database}"
    set +e; check; result=$?; set -e
    [ "$result" = 10 ] && exit 0
    [ "$result" = 0 ] || exit 1
    log="$(mktemp)"
    if ! "${EF[@]}" database update --connection "$CONN" >"$log" 2>&1; then
      grep -v -i -e password -e 'connection' "$log" | tail -40 >&2; rm -f "$log"
      echo "migrations: the update failed (the end of EF's output is above). Check the database, and restore it if needed." >&2
      exit 1
    fi
    rm -f "$log"
    left="$(pending)" || exit 1
    [ -z "$left" ] || { echo "migrations: still pending after the update: $left" >&2; exit 1; }
    echo "Applied; none are pending."
    ;;
  rollback)
    OUT="${3:?Give the file to write}"
    # every migration in order, without a database (--no-connect)
    ALL="$("${EF[@]}" migrations list --no-connect --prefix-output 2>/dev/null | sed -n 's/^data: *\([^ ]*\).*$/\1/p')"
    FIRST="$(printf '%s\n' "$EXPECTED" | head -1)"
    LAST="$(printf '%s\n' "$EXPECTED" | tail -1)"
    # the migration just before this release's first one ("0" = before any)
    BEFORE="$(printf '%s\n' "$ALL" | grep -B1 -x "$FIRST" | head -1)"
    [ "$BEFORE" = "$FIRST" ] && BEFORE=0
    [ -n "$BEFORE" ] || { echo "migrations: $FIRST isn't in the project's migrations" >&2; exit 1; }
    "${EF[@]}" migrations script "$LAST" "$BEFORE" --idempotent --output "$OUT" >/dev/null
    echo "Wrote $OUT: undoes $(printf '%s\n' $EXPECTED | wc -l | tr -d ' ') migration(s), back to $BEFORE"
    ;;
  *)
    echo "migrations: unknown action $ACTION (check, apply, or rollback)" >&2; exit 1 ;;
esac
