#!/usr/bin/env bash
#
# Checks the release notes a pull request into main adds, against
# docs/release-notes/TEMPLATE.md. Run by .github/workflows/release-notes.yml.
#
# The pull request must add exactly one docs/release-notes/vX.Y.Z.md, where:
#   - vX.Y.Z isn't tagged yet and comes after the last release's tag
#   - a "Release vX.Y" title means vX.Y.0
#   - the first line is "# vX.Y.Z: <name>", followed by a one-sentence summary
#   - it has "## What's new" or "## Fixed", and the "**Full list:**" links
#   - a minor or major release (vX.Y.0) has "## Not included yet"
#   - if the pull request adds migrations, it has an "## Upgrading ..." section
#   - nothing is left from the template: <placeholders>, vX.Y, #<issue>, comments
#
# To try it locally, from the repo root:
#   BASE_SHA=origin/main HEAD_SHA=HEAD PR_TITLE="Release v1.3" .github/scripts/check-release-notes.sh

set -euo pipefail

: "${BASE_SHA:?Set BASE_SHA to the base commit of the pull request}"
: "${HEAD_SHA:?Set HEAD_SHA to the head commit of the pull request}"
PR_TITLE="${PR_TITLE:-}"

NOTES_DIR="docs/release-notes"
MIGRATIONS_DIR="src/ResearchOutlineBuilder/Migrations"
ERRORS=0

fail() { echo "::error title=Release notes::$1"; ERRORS=$((ERRORS + 1)); }
added() { git diff --name-only --diff-filter=A "$BASE_SHA...$HEAD_SHA" -- "$1"; }

# ---------- which file ----------

NOTES="$(added "$NOTES_DIR" | grep -E "^$NOTES_DIR/v[0-9]+\.[0-9]+\.[0-9]+\.md$" || true)"
COUNT="$(printf '%s' "$NOTES" | grep -c . || true)"

if [ "$COUNT" -eq 0 ]; then
  fail "No release notes. Copy $NOTES_DIR/TEMPLATE.md to $NOTES_DIR/vX.Y.Z.md (this release's version), fill it in, and add it to this pull request."
  exit 1
fi
if [ "$COUNT" -gt 1 ]; then
  fail "Found notes for more than one release; a pull request into main releases one version: $(echo $NOTES)"
  exit 1
fi

VERSION="$(basename "$NOTES" .md)"
echo "Release notes: $NOTES ($VERSION)"

# ---------- the version ----------

if git rev-parse -q --verify "refs/tags/$VERSION" >/dev/null; then
  fail "$VERSION is already tagged: this release needs a new version."
fi

LAST_TAG="$(git tag --list 'v*' --sort=-v:refname | head -1)"
if [ -n "$LAST_TAG" ] && [ "$LAST_TAG" != "$VERSION" ] \
   && [ "$(printf '%s\n%s\n' "$LAST_TAG" "$VERSION" | sort -V | tail -1)" != "$VERSION" ]; then
  fail "$VERSION doesn't come after the last release, $LAST_TAG."
fi

if [[ "$PR_TITLE" =~ ^Release\ v([0-9]+)\.([0-9]+)(\.([0-9]+))?([^0-9.]|$) ]]; then
  EXPECTED="v${BASH_REMATCH[1]}.${BASH_REMATCH[2]}.${BASH_REMATCH[4]:-0}"
  if [ "$VERSION" != "$EXPECTED" ]; then
    fail "The title says $EXPECTED, but the notes are for $VERSION. Rename the file or fix the title."
  fi
fi

# ---------- what's in it ----------

CONTENT="$(git show "$HEAD_SHA:$NOTES")"
has() { printf '%s\n' "$CONTENT" | grep -qE "$1"; }

FIRST="$(printf '%s\n' "$CONTENT" | head -1)"
if [[ "$FIRST" != "# $VERSION: "?* ]]; then
  fail "The first line must be \"# $VERSION: <name>\" (it names the Release). It's: $FIRST"
fi

SUMMARY="$(printf '%s\n' "$CONTENT" | sed -n '2,$p' | grep -v '^[[:space:]]*$' | head -1)"
if [ -z "$SUMMARY" ] || [[ "$SUMMARY" == \#* ]]; then
  fail "Add a one-sentence summary under the first line: what this version means for someone using the app."
fi

has "^## (What's new|Fixed)" \
  || fail "Add a \"## What's new\" section (or \"## Fixed\" for a fix-only patch)."
has "^\*\*Full list:\*\*" \
  || fail "Add the \"**Full list:**\" links at the end (milestone, pull request, changes since the last release)."
if [[ "$VERSION" == *.0 ]]; then
  has "^## Not included yet" || fail "A minor or major release needs a \"## Not included yet\" section."
fi

MIGRATIONS="$(added "$MIGRATIONS_DIR" | grep -E '\.cs$' | grep -v -e '\.Designer\.cs$' -e 'ModelSnapshot\.cs$' || true)"
if [ -n "$MIGRATIONS" ]; then
  echo "This release adds migrations:"
  printf '  %s\n' $MIGRATIONS
  has "^## Upgrading" \
    || fail "This release adds migrations, so it needs an \"## Upgrading a database from vX.Y\" section naming them."
fi

LEFTOVERS="$(printf '%s\n' "$CONTENT" | grep -nE '<!--|vX\.Y|X\.Y\.Z|#<|<[A-Z][^>]*>' || true)"
if [ -n "$LEFTOVERS" ]; then
  fail "Some of the template is still there (placeholders or comments): $(printf '%s' "$LEFTOVERS" | tr '\n' ' ')"
fi

# ---------- result ----------

if [ "$ERRORS" -gt 0 ]; then
  echo "$ERRORS problem(s) with $NOTES. See $NOTES_DIR/TEMPLATE.md."
  exit 1
fi
echo "$NOTES follows the template."
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  echo "Release notes: \`$NOTES\` ($VERSION) follows the template." >>"$GITHUB_STEP_SUMMARY"
fi
