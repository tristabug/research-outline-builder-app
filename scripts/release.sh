#!/usr/bin/env bash
#
# Deploy main to Azure and publish it as a release.
#
#   scripts/release.sh v1.2.0 [--notes FILE] [--title TEXT] [--skip-tests] [--dry-run]
#
# Run it from an up-to-date main, after the "Release vX.Y" pull request is
# merged. It does the steps in docs/DEPLOYMENT.md in order and asks before
# each one that changes something outside your machine:
#
#   1. Checks: on main, nothing uncommitted, same as origin/main, the tag is new,
#      the tools are installed, and you're signed in to Azure and GitHub
#   2. Builds and runs the tests
#   3. Applies new migrations to the hosted database, if this release adds any
#      (adds a firewall rule for your IP address, and removes it afterwards)
#   4. Publishes, zips and deploys the app, then checks it answers
#   5. Waits while you check the hosted app by hand
#   6. Tags main and creates the GitHub Release
#
# --notes FILE   publish the Release with these notes (Markdown). Without it,
#                the Release is created as a draft, with the milestone's issues
#                listed, for you to finish and publish on GitHub.
# --title TEXT   the Release's name after "vX.Y.Z: ". Defaults to the name of
#                the vX.Y milestone, e.g. "Change Log & Resource Details".
# --skip-tests   build in step 2 but don't run the tests
# --dry-run      do everything local (checks, build, tests, publish, zip) but
#                nothing on Azure or GitHub: print those commands instead
#
# The resource names come from the "export" lines in docs/DEPLOYMENT.local.md,
# unless RG, APP, SQL_SERVER and SQL_DB are already set. The hosted connection
# string is read from the web app into a variable and never printed or saved.
#
# Works with the bash that comes with macOS (3.2).

set -euo pipefail

# ---------- arguments ----------

VERSION=""
NOTES_FILE=""
TITLE=""
SKIP_TESTS=false
DRY_RUN=false

usage() { sed -n '3,5p' "$0" | sed 's/^# \{0,1\}//'; exit "${1:-0}"; }

while [ $# -gt 0 ]; do
  case "$1" in
    --notes)      NOTES_FILE="${2:?--notes needs a file}"; shift 2 ;;
    --title)      TITLE="${2:?--title needs text}"; shift 2 ;;
    --skip-tests) SKIP_TESTS=true; shift ;;
    --dry-run)    DRY_RUN=true; shift ;;
    -h|--help)    usage 0 ;;
    v*)           VERSION="$1"; shift ;;
    *)            echo "Unknown argument: $1" >&2; usage 1 ;;
  esac
done

[ -n "$VERSION" ] || { echo "Give the version, e.g. scripts/release.sh v1.2.0" >&2; exit 1; }

# ---------- output and prompts ----------

if [ -t 1 ]; then B=$'\033[1m'; G=$'\033[32m'; Y=$'\033[33m'; R=$'\033[31m'; N=$'\033[0m'; else B=; G=; Y=; R=; N=; fi

step() { printf '\n%s== %s ==%s\n' "$B" "$1" "$N"; }
ok()   { printf '%s✓%s %s\n' "$G" "$N" "$1"; }
note() { printf '%s!%s %s\n' "$Y" "$N" "$1"; }
die()  { printf '%s✗ %s%s\n' "$R" "$1" "$N" >&2; exit 1; }

# Ask a yes/no question. Enter means no.
confirm() {
  local answer
  printf '%s?%s %s [y/N] ' "$Y" "$N" "$1"
  read -r answer </dev/tty || answer=""
  case "$answer" in y|Y|yes|Yes) return 0 ;; *) return 1 ;; esac
}

# Run a command that changes something on Azure or GitHub. In a dry run, print it.
live() {
  if $DRY_RUN; then
    printf '  [dry run] would run:'; printf ' %q' "$@"; printf '\n'
  else
    "$@"
  fi
}

# ---------- 1. checks ----------

step "1. Checks"

case "$VERSION" in
  v[0-9]*.[0-9]*.[0-9]*) ;;
  *) die "The version should look like v1.2.0, not $VERSION." ;;
esac
MINOR="${VERSION%.*}"

ROOT="$(git rev-parse --show-toplevel 2>/dev/null)" || die "Run this inside the repo."
cd "$ROOT"
PROJECT="src/ResearchOutlineBuilder"
[ -d "$PROJECT" ] || die "Can't find $PROJECT."

for tool in git dotnet az gh zip curl; do
  command -v "$tool" >/dev/null || die "$tool isn't installed (see One-time setup in docs/DEPLOYMENT.md)."
done
dotnet ef --version >/dev/null 2>&1 || die "The EF Core tools aren't installed: dotnet tool install --global dotnet-ef"
ok "Tools installed"

[ "$(git branch --show-current)" = "main" ] || die "Check out main first (git checkout main && git pull)."
[ -z "$(git status --porcelain --untracked-files=no)" ] || die "main has uncommitted changes. Commit or stash them first."
git fetch --quiet --tags origin
[ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || die "main isn't the same as origin/main. Run git pull (or push) first."
ok "On main, at origin/main: $(git log --oneline -1)"

git rev-parse -q --verify "refs/tags/$VERSION" >/dev/null && die "The tag $VERSION already exists."
if gh release view "$VERSION" >/dev/null 2>&1; then die "A GitHub Release for $VERSION already exists."; fi
# The last release: the highest vX.Y.Z tag below this version.
PREV_TAG=""
for tag in $(git tag -l 'v[0-9]*' --sort=-v:refname); do
  if [ "$(printf '%s\n%s\n' "$tag" "$VERSION" | sort -V | head -1)" = "$tag" ]; then PREV_TAG="$tag"; break; fi
done
ok "$VERSION is new${PREV_TAG:+ (the last release was $PREV_TAG)}"

if [ -n "$NOTES_FILE" ]; then
  [ -s "$NOTES_FILE" ] || die "The notes file $NOTES_FILE is missing or empty."
  NOTES_FILE="$(cd "$(dirname "$NOTES_FILE")" && pwd)/$(basename "$NOTES_FILE")"
fi

# Read the resource names from DEPLOYMENT.local.md, without running the file.
LOCAL_DOC="docs/DEPLOYMENT.local.md"
for name in RG APP SQL_SERVER SQL_DB; do
  if [ -z "${!name:-}" ] && [ -f "$LOCAL_DOC" ]; then
    value="$(sed -n "s/^export $name=//p" "$LOCAL_DOC" | head -1 | sed -e 's/^"\(.*\)"$/\1/' -e "s/^'\(.*\)'$/\1/")"
    [ -n "$value" ] && printf -v "$name" '%s' "$value"
  fi
  [ -n "${!name:-}" ] || die "$name isn't set, and isn't in $LOCAL_DOC (see One-time setup in docs/DEPLOYMENT.md)."
done
ok "Deploying to the web app $APP (resource group $RG)"

if $DRY_RUN; then
  note "Dry run: nothing on Azure or GitHub will change, and the Azure sign-in isn't checked"
else
  az account show >/dev/null 2>&1 || die "You're not signed in to Azure. Run az login."
  gh auth status >/dev/null 2>&1 || die "You're not signed in to GitHub. Run gh auth login."
  ok "Signed in to Azure and GitHub"
fi

# The Release's name: "v1.2.0: Change Log & Resource Details"
MILESTONE_LINE="$(gh api 'repos/{owner}/{repo}/milestones?state=all&per_page=100' \
  -q ".[] | select(.title | startswith(\"$MINOR:\")) | \"\\(.number)\\t\\(.title)\"" 2>/dev/null | head -1 || true)"
MILESTONE_NUMBER="${MILESTONE_LINE%%$'\t'*}"
MILESTONE="${MILESTONE_LINE#*$'\t'}"
if [ -z "$TITLE" ] && [ -n "$MILESTONE" ]; then TITLE="${MILESTONE#*: }"; fi
[ -n "$TITLE" ] || die "No $MINOR milestone to name the Release after. Give one with --title."
RELEASE_NAME="$VERSION: $TITLE"
ok "Release name: $RELEASE_NAME"

# A temporary folder for the publish output, the zip and logs; removed at the end.
WORK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/rob-release.XXXXXX")"
trap 'rm -rf "$WORK_DIR"' EXIT

# ---------- 2. build and test ----------

step "2. Build and test"

dotnet build --configuration Release --nologo -warnaserror --verbosity quiet \
  || die "The build failed or had warnings (they count as errors here). A NU1901-NU1904 warning means a package has a known vulnerability: update it on dev first."
ok "Built with no warnings"

if $SKIP_TESTS; then
  note "Skipping the tests (--skip-tests)"
else
  dotnet test --configuration Release --no-build --nologo --verbosity quiet \
    || die "Some tests failed. Fix them on dev and release again."
  ok "Tests passed"
fi

# ---------- 3. migrations ----------

step "3. Database migrations"

FIREWALL_RULE=""
CONN=""
cleanup() {
  unset CONN
  if [ -n "$FIREWALL_RULE" ]; then
    echo "Removing the firewall rule $FIREWALL_RULE..."
    az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n "$FIREWALL_RULE" --output none \
      || note "Couldn't remove the firewall rule $FIREWALL_RULE. Remove it in the portal (SQL server → Security → Networking)."
  fi
  [ -n "${WORK_DIR:-}" ] && rm -rf "$WORK_DIR"
}
trap cleanup EXIT

# Pending EF migrations on the hosted database, one id per line.
pending_migrations() {
  dotnet ef migrations list --project "$PROJECT" --configuration Release --no-build \
    --connection "$CONN" --prefix-output 2>/dev/null \
    | sed -n 's/^data: *\(.*\) (Pending)$/\1/p'
}

NEW_MIGRATIONS=""
if [ -n "$PREV_TAG" ]; then
  NEW_MIGRATIONS="$(git diff --name-only --diff-filter=A "$PREV_TAG" HEAD -- "$PROJECT/Migrations" \
    | grep -v -e '\.Designer\.cs$' -e 'ModelSnapshot\.cs$' | sed 's#.*/##; s/\.cs$//' || true)"
fi

if [ -z "$NEW_MIGRATIONS" ]; then
  ok "No new migrations since $PREV_TAG"
else
  echo "This release adds these migrations:"
  printf '  %s\n' $NEW_MIGRATIONS
  note "Started at $(date -u '+%Y-%m-%d %H:%M UTC'). If a migration goes wrong, restore the database to before this time (portal: the database's Restore button)."

  if $DRY_RUN; then
    live az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n "release-<time>" \
      --start-ip-address "<your IP>" --end-ip-address "<your IP>"
    live dotnet ef database update --project "$PROJECT" --connection "<hosted connection string>"
  else
    confirm "Add a firewall rule for your IP address to $SQL_SERVER, so this machine can reach the database?" \
      || die "Stopped before the migrations. Nothing on Azure has changed."
    MY_IP="$(curl -fsS --max-time 10 https://api.ipify.org)" || die "Couldn't find your IP address."
    FIREWALL_RULE="release-$(date +%Y%m%d-%H%M%S)"
    az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n "$FIREWALL_RULE" \
      --start-ip-address "$MY_IP" --end-ip-address "$MY_IP" --output none
    ok "Added the firewall rule $FIREWALL_RULE (it's removed when this script ends)"

    CONN="$(az webapp config connection-string list -g "$RG" -n "$APP" \
      --query "[?name=='ResearchOutlineContext'].value | [0]" -o tsv)"
    [ -n "$CONN" ] || die "Couldn't read the ResearchOutlineContext connection string from $APP."

    echo "Checking the hosted database (if it was paused, this waits about a minute while it resumes)..."
    # Ask EF; an error here would otherwise look like "nothing pending".
    LIST="$(dotnet ef migrations list --project "$PROJECT" --configuration Release --no-build \
      --connection "$CONN" --prefix-output 2>&1)" || die "Couldn't list the hosted database's migrations."
    PENDING="$(printf '%s\n' "$LIST" | sed -n 's/^data: *\(.*\) (Pending)$/\1/p')"
    if [ -z "$PENDING" ]; then
      ok "They're already applied (nothing is pending), so skipping to the deploy"
    else
      if [ "$(printf '%s\n' $PENDING | sort)" != "$(printf '%s\n' $NEW_MIGRATIONS | sort)" ]; then
        echo "Pending on the hosted database:"; printf '  %s\n' $PENDING
        die "That isn't the list this release adds, so nothing was applied. Check the database before going on."
      fi
      ok "Exactly those are pending on the hosted database"

      note "Deploy right after migrating: the old code can break on the new tables (see this version's section in DEPLOYMENT.md)."
      confirm "Apply them to $SQL_DB now?" || die "Stopped before the migrations. Nothing on the database has changed."
      if ! dotnet ef database update --project "$PROJECT" --configuration Release --no-build \
           --connection "$CONN" >"$WORK_DIR/migrations.log" 2>&1; then
        tail -40 "$WORK_DIR/migrations.log"
        die "The migrations failed (the end of EF's output is above). Check the database, and restore it if needed."
      fi
      AFTER="$(pending_migrations)" || die "Couldn't list the migrations after the update. Check the database."
      [ -z "$AFTER" ] || die "Some migrations are still pending after the update."
      ok "Migrations applied; none pending"
    fi
  fi

  unset CONN
  if [ -n "$FIREWALL_RULE" ]; then
    az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n "$FIREWALL_RULE" --output none
    ok "Removed the firewall rule"
    FIREWALL_RULE=""
  fi
fi

# ---------- 4. publish and deploy ----------

step "4. Publish and deploy"

dotnet publish "$PROJECT" --configuration Release --nologo --verbosity quiet -o "$WORK_DIR/publish" \
  || die "dotnet publish failed."
SETTINGS="$(cd "$WORK_DIR/publish" && ls appsettings*.json)"
[ "$SETTINGS" = "appsettings.json" ] || die "The publish output has other settings files: $SETTINGS"
(cd "$WORK_DIR/publish" && zip -rq ../app.zip .)
ok "Published and zipped ($(du -h "$WORK_DIR/app.zip" | cut -f1 | tr -d ' '))"

if ! $DRY_RUN; then
  confirm "Deploy $(git rev-parse --short HEAD) to $APP now? The live app restarts." \
    || die "Stopped before deploying.${NEW_MIGRATIONS:+ The migrations ARE applied, so deploy soon.}"
fi
live az webapp deploy --resource-group "$RG" --name "$APP" \
  --src-path "$WORK_DIR/app.zip" --type zip --clean true --output none
if ! $DRY_RUN; then
  ok "Deployed (Azure received it at $(az webapp log deployment list -g "$RG" -n "$APP" --query '[0].received_time' -o tsv))"

  HOST="$(az webapp show -g "$RG" -n "$APP" --query defaultHostName -o tsv)"
  URL="https://$HOST"
  echo "Waiting for $URL to answer (the first request after a deploy can take a minute or two)..."
  status=""
  for _ in $(seq 1 18); do
    status="$(curl -s -o /dev/null -w '%{http_code}' --max-time 30 "$URL/identity/account/login" || true)"
    [ "$status" = "200" ] && break
    sleep 10
  done
  [ "$status" = "200" ] || die "The Log in page answered $status, not 200. Check the logs: az webapp log tail -g \"$RG\" -n \"$APP\""
  ok "The Log in page answers"
fi

# ---------- 5. check by hand ----------

step "5. Check the hosted app"

if $DRY_RUN; then
  echo "  [dry run] would wait here while you check the hosted app"
else
  echo "Open $URL, log in, and go through the checks for $MINOR in docs/DEPLOYMENT.md"
  echo "(at least: My Outlines, the Resource Library, and the pages this release changed)."
  confirm "Does everything work?" || die "Stopped before tagging. The new version IS deployed; see 'If something goes wrong' in DEPLOYMENT.md."
fi

# ---------- 6. tag and release ----------

step "6. Tag and GitHub Release"

if $DRY_RUN || confirm "Tag $VERSION on main, push the tag, and create the GitHub Release \"$RELEASE_NAME\"?"; then
  live git tag -a "$VERSION" -m "$RELEASE_NAME"
  live git push origin "$VERSION"

  if [ -n "$NOTES_FILE" ]; then
    live gh release create "$VERSION" --verify-tag --title "$RELEASE_NAME" --notes-file "$NOTES_FILE"
    $DRY_RUN || ok "Published the Release: $(gh release view "$VERSION" --json url -q .url)"
  else
    # A draft, with the milestone's issues listed, to finish on GitHub.
    DRAFT="$WORK_DIR/notes.md"
    REPO_URL="$(gh repo view --json url -q .url)" || die "Couldn't find the repo on GitHub."
    {
      echo "<One or two sentences on what this version adds.>"
      echo
      echo "## What's new"
      if [ -n "$MILESTONE" ]; then
        gh issue list --milestone "$MILESTONE" --state closed --limit 200 \
          --json number,title,labels \
          -q 'sort_by(.number) | .[] | select(([.labels[].name] | index("epic")) | not) | "- \(.title) (#\(.number))"'
      fi
      echo
      if [ -n "$NEW_MIGRATIONS" ]; then
        echo "## Upgrading a database from $PREV_TAG"
        echo "Apply the new migrations ($(echo $NEW_MIGRATIONS | sed 's/[0-9]*_//g; s/ /, /g')) before running $MINOR (\`dotnet ef database update\`). See [DEPLOYMENT.md]($REPO_URL/blob/main/docs/DEPLOYMENT.md)."
        echo
      fi
      echo "## Not included yet"
      echo "<What's planned next.> See the [milestones]($REPO_URL/milestones)."
      echo
      printf '**Full list:** '
      [ -n "$MILESTONE" ] && printf '[%s milestone](%s/milestone/%s?closed=1) · ' "$MINOR" "$REPO_URL" "$MILESTONE_NUMBER"
      printf '[Changes since %s](%s/compare/%s...%s)\n' "$PREV_TAG" "$REPO_URL" "$PREV_TAG" "$VERSION"
    } >"$DRAFT"
    live gh release create "$VERSION" --verify-tag --draft --title "$RELEASE_NAME" --notes-file "$DRAFT"
    if $DRY_RUN; then
      echo "  [dry run] the draft notes would be:"; sed 's/^/    /' "$DRAFT"
    else
      ok "Created a draft Release: $(gh release view "$VERSION" --json url -q .url)"
      note "Finish the notes and choose Publish release on GitHub."
    fi
  fi
else
  note "Skipped tagging. Tag and release later with: git tag -a $VERSION && git push origin $VERSION && gh release create $VERSION"
fi

# ---------- what's left ----------

step "Left to do by hand"
echo "- Add $VERSION to the Releases table in docs/DEPLOYMENT.local.md"
echo "- Close the $MINOR epic with a comment linking the Release, and close the${MILESTONE:+ \"$MILESTONE\"} milestone"
$DRY_RUN && note "That was a dry run: nothing on Azure or GitHub changed."
exit 0
