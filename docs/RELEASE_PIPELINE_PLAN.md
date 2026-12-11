# Release Pipeline Plan

**Status:** Phase 1 done; Phase 2 built (2026-12-10). The pipeline is first used for v1.3. Phase 3 (staging and automated release testing) is planned. Once it's built, this file stays as the record of *why* the pipeline works this way. [DEPLOYMENT.md](DEPLOYMENT.md) covers *how* to release.

This plan moves releases from [`scripts/release.sh`](../scripts/release.sh), which runs on one person's machine, into GitHub Actions. The steps stay in the same order, and approvals in GitHub take the place of the script's "press Enter to continue" prompts. The app is hosted on Azure today and will move to a self-hosted server later, so the parts that depend on the host are kept separate and can be swapped.

Related: [DEPLOYMENT.md](DEPLOYMENT.md) (how releases work today), [CONTRIBUTING.md](../CONTRIBUTING.md#releasing-a-version) (the release process), [the generic release checklist](RELEASE_CHEATSHEET_GENERIC.md), and [this app's release checklist](RELEASE_CHEATSHEET.md).

## Contents

- [Goals](#goals)
- [Decisions](#decisions)
- [How a release will run](#how-a-release-will-run)
- [Swappable deploy target](#swappable-deploy-target)
- [Knowing when a release has migrations](#knowing-when-a-release-has-migrations)
- [Database backups and rollback](#database-backups-and-rollback)
- [Security](#security)
- [Phases](#phases)
- [Rolling it out](#rolling-it-out)
- [Release notes](#release-notes)
- [Decisions log](#decisions-log)

## Goals

1. **Every pull request is built and tested** before it can merge into `dev` or `main`.
2. **Releases run in GitHub, not on a laptop,** so they don't depend on one machine's setup or sign-ins.
3. **Every step that changes something live needs an approval,** and GitHub keeps a record of who approved it and when.
4. **There's always a way back.** No migration runs before a backup has been taken, and every release notes how to undo it.
5. **Moving to self-hosting changes only the deploy target,** not the pipeline.
6. **Every change runs on staging before production** (Phase 3), migrations included, and is tested there automatically.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| How a release starts | **A manual button** (`workflow_dispatch`) on the Actions tab, where you type the version (for example `v1.3.0`) | You choose when it ships. The tag is created only at the end, after sign-off, so a failed release doesn't leave a tag behind. This matches `release.sh`. |
| Migrations | **The pipeline applies them,** behind an approval, after a backup | It removes the last step done by hand. The backup covers the risk (see [Database backups and rollback](#database-backups-and-rollback)). |
| Signing in to Azure | **OIDC federated credentials,** so no Azure password or secret is stored in GitHub | This is the current recommended way, and there's no secret that could leak or expire. |
| Deploy target | **Azure now, self-hosted later,** chosen by one setting | Self-hosting is a firm plan, but not for a while (see [Swappable deploy target](#swappable-deploy-target)). |
| Cost | **Nothing extra on Azure.** Every Azure setting stays on its free default, and backups that would cost money on Azure are kept in GitHub instead. | Only free options are used. GitHub Actions minutes and artifact storage are free for public repos. |
| Staging slot | **Not on Azure.** | Slots need a more expensive App Service tier. They share the production database, so they don't make migrations any safer, and with Always On off and little traffic, they add little. |
| Staging environment | **Yes, from Phase 3:** a separate free app and database, deployed from `dev` on every merge. No `staging` branch. | Every change, and every migration, runs somewhere other than production first, at no Azure cost. With one maintainer, `dev` doesn't need to keep moving while a release is tested (see [Phase 3](#phase-3-staging-and-automated-release-testing)). |
| `release.sh` | **Kept as the fallback,** for when GitHub Actions is down | The logic both use moves into small scripts that the script and the workflow call (see [Phase 2](#phase-2-the-release-pipeline)), so the two can't drift apart. |

## How a release will run

The steps are the same as in `release.sh` today; what changes is where they run.

```
 Release vX.Y pull request merged into main
                     │
 Actions tab → "Release" → Run workflow → version: v1.3.0
                     │
 ┌─ 1. Prepare ──────▼──────────────────────────────────────────────┐
 │  Checks: on main, tag is new, version format is right             │
 │  Find new migrations since the last tag                           │
 │  Build (any warning fails it) + tests + vulnerable-package check  │
 │  Publish the app zip and the rollback SQL → artifacts             │
 └──────────────────────────────┬────────────────────────────────────┘
                                │
              ⏸ GATE 1: approve the release ("production" environment)
                                │
 ┌─ 2. Back up ─────────────────▼─── (depends on the target) ───────┐
 │  Always: record the restore point time                            │
 │  If there are migrations: export an encrypted full backup         │
 └──────────────────────────────┬────────────────────────────────────┘
 ┌─ 3. Migrate ─────────────────▼─── only if there are migrations ──┐
 │  Pending on the database must match what git found, or it stops   │
 │  Apply them with dotnet ef (scripts/lib/migrations.sh)            │
 └──────────────────────────────┬────────────────────────────────────┘
 ┌─ 4. Deploy ──────────────────▼─── (depends on the target) ───────┐
 │  Deploy the same zip that was tested in step 1                    │
 └──────────────────────────────┬────────────────────────────────────┘
 ┌─ 5. Smoke test ──────────────▼──────────────────────────────────┐
 │  /health/ready answers, and the Log in page loads                 │
 │  (waits up to about 3 minutes, for a cold start and DB resume)    │
 └──────────────────────────────┬────────────────────────────────────┘
                                │
              ⏸ GATE 2: you check the hosted app by hand, then approve
                ("release-signoff" environment)
                                │
 ┌─ 6. Tag and Release ─────────▼──────────────────────────────────┐
 │  Tag main as vX.Y.Z and push the tag                              │
 │  Publish the GitHub Release with docs/release-notes/vX.Y.Z.md,    │
 │  with the rollback SQL attached (a draft if the file is missing)  │
 └───────────────────────────────────────────────────────────────────┘
```

The run's **job summary** shows, at each step: the version, the commit, the migrations found, the restore point time, the name of the backup artifact, and what to do if the next step fails.

**If a step fails, nothing after it runs.** One gap can't be avoided: if the migrations succeed and the deploy fails, the new database schema is live with the old code. The summary says so, and the fix is to run the workflow again (it skips migrations that are already applied) or to roll back (see [Database backups and rollback](#database-backups-and-rollback)).

**One release at a time:** the workflow uses `concurrency: release` with `cancel-in-progress: false`, so a second run waits instead of overlapping the first.

## Swappable deploy target

Only three steps depend on where the app is hosted: **back up**, **migrate**, and **deploy**. Each target has its own version of these steps, all with the same inputs and outputs. The rest of the pipeline doesn't know which target it's using.

```
.github/
  workflows/
    ci.yml                     # every pull request
    release.yml                # the pipeline above; doesn't depend on the host
  actions/
    target-azure/
      azure.sh                 # firewall rule for the runner, connection string
      backup/action.yml
      migrate/action.yml
      deploy/action.yml
      cleanup/action.yml       # removes the firewall rule, even after a failure
    target-selfhost/           # added in Phase 5
      backup/action.yml
      migrate/action.yml
      deploy/action.yml
scripts/
  release.sh                   # the fallback; calls the same scripts below
  lib/
    detect-migrations.sh       # used by both the workflow and release.sh
    migrations.sh              # check, apply, and the rollback SQL
    smoke-test.sh
```

**How one target is chosen:** a repository variable, `DEPLOY_TARGET` (`azure` or `selfhost`). GitHub doesn't allow a setting inside a `uses:` path, so each step names both targets and runs only the one that matches:

```yaml
- uses: ./.github/actions/target-azure/deploy
  if: vars.DEPLOY_TARGET == 'azure'
  with: { package: app.zip, version: ${{ inputs.version }} }
- uses: ./.github/actions/target-selfhost/deploy
  if: vars.DEPLOY_TARGET == 'selfhost'
  with: { package: app.zip, version: ${{ inputs.version }} }
```

The runner is chosen the same way: `runs-on: ${{ vars.DEPLOY_TARGET == 'selfhost' && 'self-hosted' || 'ubuntu-latest' }}`.

**What each target's steps take in and give back:**

| Step | Takes | Gives back | Azure version | Self-hosted version (Phase 5) |
|---|---|---|---|---|
| **backup** | version, whether there are migrations | `restore_point` (UTC time), `backup_id` | Records the time for Azure's automatic point-in-time restore. If there are migrations: exports a BACPAC with `sqlpackage`, encrypts it, and saves it as a run artifact. | `BACKUP DATABASE` to a dated `.bak`, then a copy off the server |
| **migrate** | the migration list from git (the job has built the project and installed dotnet-ef) | the migrations applied | Adds a firewall rule for the runner's IP, reads the connection string from the web app, runs `scripts/lib/migrations.sh apply`; the cleanup step removes the rule (even if a step fails) | Runs `scripts/lib/migrations.sh apply` against the local database; no firewall step |
| **deploy** | app zip, version | `app_url` | `az webapp deploy --type zip --clean true` | Unzips to `releases/<version>/`, switches the `current` symlink, restarts the service. Rolling back means switching the symlink back. |

**What stays the same on both targets:** the zip is framework-dependent .NET, which runs anywhere .NET 10 is installed, and the migrations run with `dotnet ef` from the same commit, through the same `scripts/lib/migrations.sh` as `release.sh`.

## Knowing when a release has migrations

There are two checks, as in `release.sh`. Both must agree before anything is applied.

1. **What git says (what's expected).** The new migration files are the ones **added** under `src/ResearchOutlineBuilder/Migrations/` since the last tag:

   ```bash
   PREV_TAG=$(git describe --tags --abbrev=0)
   git diff --name-only --diff-filter=A "$PREV_TAG" HEAD -- src/ResearchOutlineBuilder/Migrations
   ```

   If any are found, the pipeline sets `has_migrations=true`, and the full backup and the migrate step run only when it's set.

2. **What the database says (what's real).** Before applying anything, the list of migrations **pending** on the database must exactly match the list from git. If it doesn't, the pipeline stops and changes nothing. That catches drift, such as a migration applied by hand.

**Rules that keep these checks honest:**

- `actions/checkout` must use `fetch-depth: 0`. By default it fetches no history or tags, so `git describe` finds no tag and the check is wrong.
- **First release, or no earlier tag:** every migration counts as new, and the database check decides.
- **A migration that already shipped was edited:** the release stops. `--diff-filter=A` sees only added files, so the pipeline also checks for *changed* migration files since the last tag, leaving out `ResearchOutlineContextModelSnapshot.cs`, which changes with every migration. A shipped migration is never edited: add a new one instead.

## Database backups and rollback

Every release with migrations makes three ways back. A release without migrations makes the first one only.

| Layer | When | What it is | Cost | How to use it |
|---|---|---|---|---|
| **1. Restore point** | Every release | The exact UTC time just before migrating, shown in the job summary and the Release notes. Azure SQL keeps automatic point-in-time backups for 7 days. | Free | In the portal, use the database's **Restore** to that time. This creates a **new** database: point the web app's connection string at it. Anything written after that time is lost. |
| **2. Rollback SQL** | Releases with migrations | `dotnet ef migrations script <new> <previous>`, the SQL that undoes this release's migrations, attached to the run and the Release | Free | Run it against the database, then deploy the previous version. It undoes the schema and keeps the other data, but data in tables this release added is lost. |
| **3. Full backup** | Releases with migrations | A BACPAC export (the schema and all the data) made with `sqlpackage` just before migrating. It's encrypted with a passphrase and saved as an artifact of the run. | Free: GitHub artifact storage, not Azure | Download it, decrypt it, and import it into a local SQL Server (free) to read or recover data. To replace the hosted database, import it into Azure as a new database (see the note below). |

**How long backups are kept:** Azure's automatic backups stay at the free default of **7 days**. Full backups are kept as run artifacts for **90 days**, the most GitHub allows. To keep one longer, download it and store it somewhere private. Nothing is copied on a schedule: a full backup is made only during a release with migrations.

**Why the full backup is encrypted:** in a public repo, anyone signed in to GitHub can download a run's artifacts. The backup holds every account and every outline, so it's encrypted with AES-256 (`gpg --symmetric`) before it's uploaded. The passphrase is an environment secret, `BACKUP_PASSPHRASE`, and a copy of it lives in your password manager. **Without the passphrase, the backup can't be opened.**

**Restoring on Azure always creates a new database,** whether from the restore point or a full backup. You point the app's connection string at the new database, check it, then delete the broken one, so you're back to paying for one database. It's only needed in an emergency.

**A restore drill** (once, during [Rolling it out](#rolling-it-out), and then once a year): import the latest full backup into a local SQL Server (free), point a local run of the app at it, and check that the data is there. A backup that has never been restored isn't known to work.

**Choosing a way back:**

- **The code is broken but the schema is fine:** redeploy the previous version: run the workflow on the previous tag with `redeploy: true`. That deploys the tag's code and skips the migrations, the new tag, and the Release. There's no database change to undo.
- **A migration went wrong, and the data written since doesn't matter:** layer 1 (within 7 days), otherwise layer 3.
- **A migration went wrong, and data written since does matter:** layer 2, after checking what it drops.

## Security

The repo is **public**, so workflow files and Actions **logs can be read by anyone.**

- **Azure sign-in:** an Entra app registration with a federated credential that trusts **only** `repo:tristabug/research-outline-builder-app:environment:production`. A pull request from a fork, or any other branch or workflow, can't use it.
- **Least access:** that identity gets only what the pipeline needs: *Website Contributor* on the web app (deploy, read the connection string) and *SQL Server Contributor* on the SQL server (firewall rules). It gets nothing across the whole subscription.
- **Resource names stay out of the logs:** `RG`, `APP`, `SQL_SERVER`, and `SQL_DB` are stored as **environment secrets**, not variables, so they're masked in the public logs. That keeps them as private as `DEPLOYMENT.local.md` does today. The Azure client, tenant, and subscription IDs are environment secrets too. The connection string is read at run time, masked with `::add-mask::`, and never saved. `BACKUP_PASSPHRASE` encrypts the full backups (see [Database backups and rollback](#database-backups-and-rollback)). `HEALTH_READY_KEY` is the key for `/health/ready`, the same value as the web app's `HealthChecks__ReadyKey` setting; without it, that endpoint is Not Found, so nobody else can keep the database awake with it.
- **Environments:**
  - `production`: you are the required reviewer, deploys only from `main` and `v*` tags (tags, for `redeploy`), and it holds the secrets above.
  - `release-signoff`: you are the required reviewer, and it holds no secrets.
  - **Prevent self-review** stays **off** on both. One person maintains this repo, so you approve your own runs. The gates are deliberate pauses, not a review by someone else.
- **Workflow permissions:** each workflow declares only what it needs (`permissions:`), as `guard-main.yml` already does. `id-token: write` is given only to the jobs that sign in to Azure.
- **Third-party actions are pinned to a commit SHA,** and Dependabot keeps those pins up to date.
- **Self-hosted runner (Phase 5):** a self-hosted runner on a public repo could run code from a fork's pull request, so it's used **only** by jobs in the `production` environment. CI always runs on GitHub's runners, and **Require approval for all outside collaborators** is turned on for fork pull requests.

## Phases

### Phase 1: CI on every pull request

- [x] `ci.yml`: on pull requests into `dev` and `main`, run restore, a Release build with warnings as errors, the tests, and `dotnet list package --vulnerable` (which fails on NU1901 to NU1904, as `release.sh` does)
- [x] Make **CI** a required check on `dev` and `main`, next to Main branch guard. **Don't require approving reviews:** one person maintains this repo, and GitHub doesn't let you approve your own pull request, so that would block every merge. The automated checks are the gate.
- [x] `dependabot.yml`: NuGet and GitHub Actions, weekly, with pull requests into `dev`
- [x] Pin the actions used in existing workflows to a commit SHA
- [x] Release notes check: on pull requests into `main`, check `docs/release-notes/vX.Y.Z.md` against [the template](release-notes/TEMPLATE.md) (see [Release notes](#release-notes))

**Done when:** a pull request that breaks the build or a test can't be merged.

**Done 2026-12-10** in #104, with the Protect main and Protect dev rulesets (see [Checks on pull requests](../CONTRIBUTING.md#checks-on-pull-requests)). Its first CI run caught a real vulnerability in `dev` (ASP.NET Core 10.0.14, GHSA-47j5-f64q-w7xc), fixed in #103.

### Phase 2: The release pipeline

App changes (a pull request into `dev`, then released the usual way):

- [x] Health checks: `/health` (only that the app is running; it doesn't touch the database, so an uptime monitor won't keep the serverless database awake and running up costs) and `/health/ready` (checks the database; only the pipeline calls it)
- [x] Application Insights for errors and request failures, using the free monthly allowance, with an alert on a jump in failed requests

Pipeline:

- [x] Move the logic both use into `scripts/lib/` (detecting migrations, checking pending migrations, the smoke test), and have `release.sh` call those scripts
- [x] Azure: an app registration with the federated credential and the role assignments in [Security](#security)
- [x] GitHub: the `production` and `release-signoff` environments, the secrets, and `DEPLOY_TARGET=azure`
- [x] `.github/actions/target-azure/{backup,migrate,deploy}`
- [x] `release.yml`, with a `dry_run` input that runs everything up to Gate 1 and stops before anything outside GitHub changes, and a `redeploy` input that deploys an existing tag with no migrations, tag, or Release
- [x] Generate `BACKUP_PASSPHRASE` and save it in the environment and in your password manager
- [x] Step 6 publishes `docs/release-notes/vX.Y.Z.md` as the Release, or a draft if the file is missing
- [x] Docs: update [Releasing a version](../CONTRIBUTING.md#releasing-a-version) so the Release pull request includes the notes file; rewrite DEPLOYMENT.md so the pipeline is the usual way to release and `release.sh` is the fallback, and finish the two release checklists

**Done when:** a real release runs from the Actions tab from start to finish, with both gates, and the restore drill has passed.

**Built 2026-12-10:** the health checks (#106), Application Insights with the Privacy page's Diagnostics section and a free Failure Anomalies email alert (#108), `release.sh` (#107), and the pipeline itself (this file's pull request). The Azure and GitHub setup is done, `BACKUP_PASSPHRASE` included. v1.2.0 was released with `release.sh` on 2026-12-10, which brought the workflow to `main`. Left: the first run at v1.3 and the restore drill.

### Phase 3: Staging and automated release testing

**Status:** planned 2026-12-10, not started. Three questions are still open (see the end of this phase). It's built as part of **v2.0: Reliability & Staging** (after v1.3), tracked in epic #122, which also holds the other reliability gaps ranked by risk: the restore drill, free-tier warnings, an uptime alert, monthly backups, and CodeQL.

Today, the first place a release runs on Azure is production, and the check at Gate 2 is done by hand. Phase 3 adds a **staging environment**, a second, free copy of the hosted app with its own database, where every change runs first, migrations included, and is tested automatically before it can be released.

#### Environment, not branch

Staging is an **environment** (a running app plus a database and its settings), not a **branch**. Branches hold code; environments run it. Code reaches staging by merging into `dev`, so there's no `staging` branch:

| Branch | Runs on | Gets there by |
|---|---|---|
| `dev` | **Staging** | Every merge into `dev` deploys to staging automatically |
| `main` | **Production** | The Release workflow, with both gates, as in Phase 2 |

A `staging` branch between `dev` and `main` is the other common setup: merging `dev` into `staging` deploys it. It lets `dev` keep moving while a release is tested, since staging holds still until the next merge into it. With one person working on this repo, nothing merges into `dev` while a release is being tested, so a third branch would only add a merge per release and another history to keep in step. If more people join, add one then: the staging environment stays the same, only what triggers its deploy changes.

#### The environments

| | Local (your Mac) | CI (GitHub Actions) | **Staging (new)** | Production |
|---|---|---|---|---|
| **Purpose** | Build and try things | Check every pull request | Rehearse the release on a copy of production's setup | The real app |
| **Used by** | You | Nobody: it runs on its own | You, Playwright, and Claude | Everyone who uses the app |
| **Code** | Any branch | The pull request | The latest `dev` | The latest tag on `main` |
| **How code gets there** | `dotnet run` | Every pull request | **Every merge into `dev`** | The Release workflow |
| **Database** | SQL Server in Docker | A throwaway SQLite database per test | Its own Azure SQL database (free offer, auto-pause) | Azure SQL (free offer, auto-pause) |
| **Data** | Sample data and what you add | Made by each test, then thrown away | **Sample data and test accounts, all made up** | Real accounts and outlines |
| **Migrations** | Applied by hand | Not used: the tests build the schema | **Applied on every deploy: the first real run of each one** | Applied at release, after a backup |
| **Backups** | Not needed | Not needed | **None:** it can be rebuilt from the migrations at any time | Restore points, and an encrypted full backup when there are migrations |
| **App mode** | `Development` (detailed error pages) | Testing | **`Staging`** (behaves like production: only `Development` shows error details) | `Production` |
| **Secrets** | `appsettings.Development.json`, never committed | None | The GitHub **`staging`** environment | The GitHub `production` environment |
| **Monitoring** | The console | Test results | Logs only; Application Insights stays off | Application Insights and the failure alert |
| **Automated tests** | The test suite | Build, 284 tests, vulnerable packages | **Playwright, then Claude's pass, signed in** | The signed-out smoke test only |
| **Who can reach it** | Your Mac | Nobody | Anyone with the address (open question 1) | Everyone |
| **Azure cost** | — | — | **$0:** the existing free App Service plan, and a free-offer database | $0 |

What makes staging worth having is that it matches production: the same App Service and Azure SQL, the same app mode, and migrations applied the same way, so what passes there has already run the way it will in production. The one deliberate difference is the data: **staging never gets a copy of production's data,** because that holds real people's accounts.

#### How it runs

```
 Pull request merged into dev
                     │
 ┌─ staging.yml ─────▼─────────────────────────────────────────────┐
 │  Build + tests (as CI)                                           │
 │  Migrate the staging database (no backup: it can be rebuilt)     │
 │  Deploy to staging, then the smoke test                          │
 │  Playwright: the core checks, signed in as test accounts         │
 │  Claude: tests what changed since the last release (optional)    │
 │  Job summary: the results, the report, and the screenshots       │
 └──────────────────────────────┬───────────────────────────────────┘
                                │
 Release vX.Y pull request dev → main, opened once staging has passed
                                │
 ┌─ release.yml (Phase 2) ──────▼───────────────────────────────────┐
 │  1. Prepare: also checks that this exact code passed on staging  │
 │  Gate 1 → back up, migrate, deploy, smoke test → Gate 2 → tag    │
 └──────────────────────────────────────────────────────────────────┘
```

- **Same code, checked:** the Release pull request's merge commit on `main` is a new commit, but its files are the same as `dev`'s. Prepare compares the git tree (`HEAD^{tree}`) with the last tree that passed on staging, and stops if they differ.
- **Gate 2 gets easier:** you read the staging report and production's smoke test instead of clicking through the app. You still approve it yourself.
- **One staging run at a time** (`concurrency: staging`), and the next merge waits for it.

#### Release testing

- **Playwright** (scripted, the same result every run, free on GitHub's runners): sign in; open My Outlines and the Resource Library; open Resource Details and see a **Created** entry; edit a field and see an **Edited** entry; check the Privacy page. These are the checks Gate 2 used to do by hand, and each release adds its own.
- **Claude's pass** (optional, advisory): `claude -p` with a browser tool and a prompt built from what changed since the last release. It tests the new features on staging and writes a report with screenshots ending in pass, fail, or "needs a look". It finds what nobody wrote a test for, but it's slower and its results can vary, so it **never blocks a release on its own**: the report goes into the job summary for you to read.
- **Test data:** on staging, the tests use their own accounts and can create and edit freely. Production never has a test account; it only gets the signed-out smoke test.

#### Security

- **A separate identity for staging:** a second Entra app registration, trusted only for `environment:staging`, with *Website Contributor* on the staging app alone. Code on `dev` hasn't been released, so it must never run with an identity that can change production.
- **Its own database login:** the staging app's connection string uses a SQL login that can reach only the staging database.
- **The `staging` environment** deploys only from `dev` and has no required reviewer: staging is meant to update on every merge.
- **Not listed by search engines:** in the `Staging` app mode, every response carries `X-Robots-Tag: noindex`.

#### Checklist

Azure (all free; check before creating anything):

- [ ] Confirm that a second app on the existing Free (F1) plan doesn't take from production's daily CPU allowance, or find another free option
- [ ] Confirm how many free-offer databases the subscription allows, and create the staging database on the same server, with auto-pause and "stop when the free limit is reached"
- [ ] The staging web app, with `ASPNETCORE_ENVIRONMENT=Staging` and its own `HealthChecks__ReadyKey`
- [ ] The staging app registration, its federated credential and role, and the staging SQL login

GitHub:

- [ ] The `staging` environment (deploys from `dev` only) and its secrets
- [ ] `staging.yml`: build, migrate, deploy, smoke test, Playwright, and optionally Claude, all using the same `target-azure` actions as the release
- [ ] A `reset` input that rebuilds the staging database from nothing (`database update 0`, then all migrations), which also rehearses every migration's rollback
- [ ] `release.yml` Prepare: stop unless this tree passed on staging

App and tests:

- [ ] `X-Robots-Tag: noindex` in the `Staging` app mode
- [ ] A Playwright project under `tests/`, with the core checks above
- [ ] Claude's pass: the prompt, the browser tool, and where the report goes

Docs: DEPLOYMENT.md, CONTRIBUTING.md (merging into `dev` now deploys), and both release checklists.

**Done when:** a merge into `dev` deploys to staging and passes Playwright, and a release is blocked when its code hasn't passed on staging.

#### Open questions

1. **Who can reach staging.** The data is made up, so the low-effort option is the address plus `noindex`. The stricter option turns sign-up off on staging and creates the test accounts with a script, so nobody else can sign up.
2. **Where Claude's pass runs.** In the pipeline it needs an **Anthropic API key, billed per use** (not an Azure cost, but a cost). From your Mac it uses your existing Claude plan, and the pipeline runs only Playwright.
3. **The test accounts.** How they're created and reset on staging, and where their passwords live (a `staging` environment secret, and your Keychain for runs from your Mac).

### Phase 4: Later, if it's needed

- **Auto-generated release notes** from Conventional Commits (release-please), if writing notes from the milestone becomes a chore.

### Phase 5: Self-hosting (when the move happens)

- [ ] The server: Linux, .NET 10 runtime, the app as a systemd service, Caddy for HTTPS, and Cloudflare Tunnel so no ports are opened to the internet
- [ ] The database: SQL Server Express (free, capped at 10 GB) or PostgreSQL (needs a provider change and new migrations). This needs its own plan.
- [ ] Backups: scheduled full and log backups, a copy kept off the server, and a restore drill
- [ ] A self-hosted runner, used only by the `production` environment's jobs
- [ ] `.github/actions/target-selfhost/{backup,migrate,deploy}`, with the same inputs and outputs as the Azure versions
- [ ] Staging moves too: a second app and database on the server, or a container, fed from `dev` the same way
- [ ] Switch `DEPLOY_TARGET` to `selfhost`, release, and check. Keep the Azure resources until one release cycle has passed on the server, then delete them.

## Rolling it out

1. Phase 1 goes into `dev` like any other change. Check that it fails a broken pull request on purpose.
2. Merge the Phase 2 app changes, and release them **with `release.sh`**, so the health checks are live before the pipeline relies on them.
3. Run `release.yml` with `dry_run: true` on `main` until it reaches Gate 1 cleanly.
4. **The first real run is a small release** (a patch, or a release without migrations), with `release.sh` ready in case it's needed.
5. **The first release with migrations:** before Gate 1, read the job summary's migration list and the rollback SQL. After it ships, do the restore drill using that release's full backup.

## Release notes

Release notes follow a fixed standard, so Claude writes and publishes them, and nobody reviews them by hand.

- **The standard:** [docs/release-notes/TEMPLATE.md](release-notes/TEMPLATE.md), based on the v1.1.0 notes. It sets the sections (What's new; Fixed; Upgrading, which is required when a release has migrations or changes a setting; Not included yet; the Full list links) and the rules: written for people who use the app, one bullet per change with its issue numbers, the app's own words, and nothing private.
- **Where they're written:** Claude adds `docs/release-notes/vX.Y.Z.md` to the **Release vX.Y pull request** (or the hotfix pull request), from the milestone's closed issues.
- **The check:** on every pull request into `main`, CI fails if the notes file is missing for the version in the pull request's title, if the version inside the file doesn't match, if a required heading is missing, or if the release adds migrations and the file has no Upgrading section. A pull request that doesn't follow the standard can't merge.
- **Publishing:** at step 6, the pipeline publishes the Release with the file as it is, named from its first line, with the rollback SQL attached. If the file is missing (only possible when the run is started by hand on a commit that skipped the check), it creates a **draft** Release instead.
- **What stays out of the notes:** the restore point time and the backup artifact name go in the run's job summary, not the public Release.

## Decisions log

| Date | Decision |
|---|---|
| 2026-12-10 | Scope: Phases 1 and 2 now, plus Dependabot and Application Insights. No Azure staging slot. |
| 2026-12-10 | Nothing that costs extra on Azure. Point-in-time restore stays at the 7-day default, and full backups are encrypted BACPACs kept in GitHub artifacts for 90 days instead of database copies. |
| 2026-12-10 | Claude writes the release notes in the Release pull request, following [the template](release-notes/TEMPLATE.md). CI checks them, and the pipeline publishes them without a review by hand. |
| 2026-12-10 | The deploy target can be swapped (Azure now, self-hosted later). |
| 2026-12-10 | A `redeploy` option deploys an earlier tag without migrating or tagging, as the way back when only the code is broken. |
| 2026-12-10 | One person maintains this repo: pull requests need no approving reviews, and the release gates are self-approved (Prevent self-review off). |
| 2026-12-10 | Phase 1 done: CI, the release notes check, Dependabot, pinned actions, and the Protect dev ruleset. Protect main now requires `build-and-test` and `release-notes`. |
| 2026-12-10 | Migrations run with `dotnet ef` from the same commit, not a migration bundle, so the pipeline and `release.sh` share `scripts/lib/migrations.sh`. |
| 2026-12-10 | `/health/ready` needs a key (`HEALTH_READY_KEY`), since it wakes the database and would otherwise let anyone keep it awake. |
| 2026-12-10 | Application Insights is added, with the Privacy page rewritten to say what it records and that it's kept 30 days. The workspace is capped at 0.1 GB a day, and the free Failure Anomalies alert emails a personal address. |
| 2026-12-10 | Steps 2–5 are one job, so Gate 1 is one approval. A dry run works from any branch; a release only from `main`; a redeploy only from its tag. |
| 2026-12-10 | This plan stays as the record of decisions once it's built. DEPLOYMENT.md holds the how-to. |
| 2026-12-10 | Phase 3 planned: a free staging environment deployed from `dev` (an environment, not a branch), with Playwright and an optional Claude pass testing it, and a release blocked unless its code passed there. The old "Later" list becomes Phase 4 and self-hosting Phase 5. Open: who can reach staging, where Claude's pass runs, and the test accounts. |
| 2026-12-11 | Phase 3 is built in its own version, v2.0: Reliability & Staging (epic #122), after v1.3 and before Word export (now v3.0), together with the other reliability gaps ranked by risk. |
