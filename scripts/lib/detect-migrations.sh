#!/usr/bin/env bash
#
# Lists the EF Core migrations a release adds: the migration files added since
# the last release's tag, one migration id per line (e.g. 20261208174816_AddChangeLog),
# oldest first. Prints nothing when there are none.
#
#   scripts/lib/detect-migrations.sh <previous tag> [<commit>]
#
# With no previous tag (the first release), every migration counts as new.
# Fails, without listing anything, if a migration that already shipped was
# edited since that tag: shipped migrations are never changed, a new one is
# added instead. The model snapshot changes with every migration, so it's left out.
#
# Used by scripts/release.sh and .github/workflows/release.yml. Needs the tags
# and history (in GitHub Actions, actions/checkout with fetch-depth: 0).

set -euo pipefail

PREV_TAG="${1-}"
COMMIT="${2:-HEAD}"
DIR="src/ResearchOutlineBuilder/Migrations"

# just the migrations: not their .Designer.cs files, and not the model snapshot
only_migrations() { grep -E '\.cs$' | grep -v -e '\.Designer\.cs$' -e 'ModelSnapshot\.cs$' || true; }

if [ -z "$PREV_TAG" ]; then
  git ls-tree -r --name-only "$COMMIT" -- "$DIR" | only_migrations | sed 's#.*/##; s/\.cs$//' | sort
  exit 0
fi

git rev-parse -q --verify "refs/tags/$PREV_TAG" >/dev/null \
  || { echo "detect-migrations: no tag $PREV_TAG (are the tags fetched?)" >&2; exit 2; }

EDITED="$(git diff --name-only --diff-filter=MDR "$PREV_TAG" "$COMMIT" -- "$DIR" \
  | grep -v 'ModelSnapshot\.cs$' || true)"
if [ -n "$EDITED" ]; then
  echo "detect-migrations: these migration files shipped in $PREV_TAG and were changed or removed since:" >&2
  printf '  %s\n' $EDITED >&2
  echo "A migration that shipped is never edited: undo the change and add a new migration instead." >&2
  exit 3
fi

git diff --name-only --diff-filter=A "$PREV_TAG" "$COMMIT" -- "$DIR" \
  | only_migrations | sed 's#.*/##; s/\.cs$//' | sort
