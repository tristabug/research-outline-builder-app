# Release Cheat Sheet: Research Outline Builder

The release steps, commands, and checks for this app. It's the [generic cheat sheet](RELEASE_CHEATSHEET_GENERIC.md) filled in for ASP.NET Core on .NET 10, EF Core, Azure App Service, and Azure SQL. The reasons behind each choice are in [RELEASE_PIPELINE_PLAN.md](RELEASE_PIPELINE_PLAN.md). The step-by-step guide for releasing by hand is in [DEPLOYMENT.md](DEPLOYMENT.md).

> **The pipeline is built, but GitHub only runs it from `main`.** It reaches `main` with the v1.2 release, so **release v1.2 with [`scripts/release.sh`](#fallback-releasesh)**, and use the pipeline from v1.3 on. Its first run should be a dry run (`-f dry_run=true`).

## Contents

- [This app's values](#this-apps-values)
- [Every release](#every-release)
- [Hotfix](#hotfix)
- [When something goes wrong](#when-something-goes-wrong)
- [Handy commands](#handy-commands)
- [Fallback: release.sh](#fallback-releasesh)
- [Setup reference](#setup-reference)

## This app's values

| What | Value |
|---|---|
| Branches | Work goes into `dev`. Releases and hotfixes go into `main`, enforced by [Main branch guard](../.github/workflows/guard-main.yml). |
| Build | `dotnet build ResearchOutlineBuilder.slnx -c Release -warnaserror` |
| Test | `dotnet test ResearchOutlineBuilder.slnx -c Release` (xUnit, SQLite in memory, about 30 s) |
| Package | `dotnet publish src/ResearchOutlineBuilder -c Release`, zipped (framework-dependent; the zip holds the folder's contents, not the folder) |
| Migrations | EF Core, in `src/ResearchOutlineBuilder/Migrations/`. Found by `scripts/lib/detect-migrations.sh` and applied with `dotnet ef` by `scripts/lib/migrations.sh`, in both the pipeline and `release.sh`. |
| Database | Azure SQL, serverless, auto-pause (the first connection after a pause waits about 1 minute) |
| Host | Azure App Service, Linux, Always On off. `DEPLOY_TARGET=azure`. |
| Health | Running: `/health` · Ready: `/health/ready` *(added in Phase 2)* |
| Workflows | `ci.yml` (pull requests), `release.yml` (releases), plus the existing project workflows |
| Private values | `docs/DEPLOYMENT.local.md` (gitignored): resource names and the releases table |
| Release notes | `docs/release-notes/vX.Y.Z.md`, from [the template](release-notes/TEMPLATE.md) |

## Every release

### 1. Before: the Release pull request

- [ ] Every issue in the vX.Y milestone is closed
- [ ] README **Status**, **Backlog**, and screenshots are up to date (a pull request into `dev`)
- [ ] Claude writes the notes: `cp docs/release-notes/TEMPLATE.md docs/release-notes/vX.Y.Z.md`, filled in from the milestone's closed issues
- [ ] Open the **Release vX.Y** pull request, `dev` → `main`, listing the issues
- [ ] CI passes: the build, the tests, vulnerable packages, Main branch guard, and the **release notes check**
- [ ] New migrations since the last tag? Check before merging:

  ```bash
  git diff --name-only --diff-filter=A "$(git describe --tags --abbrev=0)" origin/dev -- src/ResearchOutlineBuilder/Migrations
  ```

  If there are any: does v(previous) still run against the new schema (expand/contract)? Does the notes file have an **Upgrading** section?
- [ ] Merge with **Create a merge commit** (not squash or rebase)

### 2. Run it *(pipeline)*

From the **Actions** tab: **Release → Run workflow**, branch `main`, version `vX.Y.Z`. Or from the terminal:

```bash
gh workflow run release.yml --ref main -f version=vX.Y.Z
gh run watch
```

Add `-f dry_run=true` to stop before anything outside GitHub changes.

| Step | What it does | What you do |
|---|---|---|
| 1. Prepare | Checks, build, tests, finds migrations, the zip, the rollback SQL (artifacts `app-vX.Y.Z`, `rollback-vX.Y.Z`) | Nothing |
| ⏸ **Gate 1** | Waits for **production** approval | Read the job summary: the commit, the migrations, the tests passed. Then **Review deployments → Approve**. |
| 2. Back up | Notes the restore point. If there are migrations, also an encrypted BACPAC (`db-backup-vX.Y.Z`). | Note the restore point time from the summary |
| 3. Migrate | Only if there are migrations: firewall rule → the pending list must match git → `dotnet ef database update` → rule removed at the end of the job | Nothing |
| 4. Deploy | `az webapp deploy` of the step 1 zip | Nothing |
| 5. Smoke test | `/health/ready` and the Log in page, up to about 3 minutes | Nothing |
| ⏸ **Gate 2** | Waits for **release-signoff** approval | Do [the Gate 2 checks](#gate-2-checks), then approve, or reject to stop before the tag |
| 6. Tag + Release | Tags `main`, publishes `docs/release-notes/vX.Y.Z.md`, attaches `rollback-vX.Y.Z.sql` | Nothing |

### Gate 2 checks

On the hosted app (the first page can take up to 2 minutes if the database was paused):

- [ ] **Log in** works, and your email shows in the navbar
- [ ] **My Outlines** loads; open an outline
- [ ] **Resource Library** loads; **View** a resource opens **Resource Details** with its change log
- [ ] Edit a field and save: an **Edited** entry appears (change it back afterwards)
- [ ] The **Privacy** page loads from the footer
- [ ] **This version's checks:** the version's section in [DEPLOYMENT.md](DEPLOYMENT.md), or the "What's new" bullets in its notes

### 3. After

- [ ] The Release is published, and its notes and rollback SQL are there
- [ ] Watch the logs for a few minutes: `az webapp log tail -g "$RG" -n "$APP"`
- [ ] Add the version, the date, and the **restore point** to the Releases table in `docs/DEPLOYMENT.local.md`
- [ ] Close the epic (with a comment linking the Release) and the milestone

## Hotfix

1. Branch from `main`. Open a pull request into `main` with the **`hotfix`** label, including `docs/release-notes/vX.Y.Z.md` for the patch version (for example `v1.2.1`).
2. CI and the notes check pass, then merge.
3. Run the release with the patch version (the same gates and backups).
4. Merge `main` into `dev`, so `dev` has the fix.

## When something goes wrong

| What happened | What to do |
|---|---|
| Failed before Gate 1 | Nothing on Azure changed. Fix it and run again. |
| The backup failed | Nothing on the database changed. Don't migrate without it: fix it and run again. |
| The migration failed | Read the error in the step's log. If the schema is half-changed, restore (below). |
| The migration succeeded and the deploy failed | The new schema is running with the old code. **Run again soon** (applied migrations are skipped) or roll back. |
| The smoke test failed | `az webapp log tail` and reload: was the database just resuming? If it's broken, redeploy the previous version. |
| A problem at Gate 2 | **Reject** (no tag, no Release), then roll back. |
| An error page with a reference | Find it in the logs: see [Watching the logs](DEPLOYMENT.md#watching-the-logs) |

### Ways back

**The code is broken but the schema is fine: redeploy the previous version.** *(Pipeline)* This deploys an existing tag, with no migrations, no new tag, and no new Release:

```bash
gh workflow run release.yml --ref vX.Y.(previous) -f version=vX.Y.(previous) -f redeploy=true
```

Without the pipeline: check out the tag, then publish, zip, and deploy as in [Deploy a new version](DEPLOYMENT.md#deploy-a-new-version).

**A migration went wrong, within 7 days, and data written since doesn't matter: restore point.**
1. In the portal, open the database → **Restore** → **Point-in-time**, choose the restore point time, and give the new database a name, e.g. `<db>-restored`. This creates a new database.
2. Change the database name in the web app's `ResearchOutlineContext` connection string (**Settings → Environment variables → Connection strings**) to the new database, and save. The app restarts.
3. Redeploy the previous version (above), then check the app.
4. Once it's working, delete the broken database, so you're back to paying for one.

**A migration went wrong, and data written since matters: rollback SQL.**
1. `gh release download vX.Y.Z -p 'rollback-*.sql'`, or download it from the run's artifacts if there's no Release.
2. Read it first: it drops what this release added, including data in new tables.
3. Run it with the portal's **Query editor** on the database (the portal offers to add your IP address to the firewall; remove it afterwards).
4. Redeploy the previous version.

**Past the 7 days, or the restore point won't do: the full backup.**

```bash
gh run download <run id> -n db-backup-vX.Y.Z
gpg --output rob.bacpac --decrypt rob-vX.Y.Z.bacpac.gpg
```

The passphrase is in your password manager, under `BACKUP_PASSPHRASE`. Then import it:

- **To look at it or recover rows (free):** into the local Docker SQL Server from the [README](../README.md#macos--linux-docker):

  ```bash
  sqlpackage /Action:Import /SourceFile:rob.bacpac /TargetServerName:localhost,1433 \
    /TargetDatabaseName:rob_restore /TargetUser:sa /TargetPassword:'<sa password>' /TargetTrustServerCertificate:True
  ```

- **To replace the hosted database:** the same command against the Azure SQL server (with a firewall rule for your IP address) and a new database name. Then switch the connection string and delete the broken database, as with the restore point.

Delete `rob.bacpac` and any downloaded backups when you're done: they hold every account and outline.

## Handy commands

```bash
# Paste the variables block from docs/DEPLOYMENT.local.md first
az webapp log tail -g "$RG" -n "$APP"
az sql db show -g "$RG" -s "$SQL_SERVER" -n "$SQL_DB" --query status -o tsv
az webapp log deployment list -g "$RG" -n "$APP" --query "[0].received_time" -o tsv

git describe --tags --abbrev=0
git diff --name-only --diff-filter=A "$(git describe --tags --abbrev=0)" HEAD -- src/ResearchOutlineBuilder/Migrations
git diff --name-only --diff-filter=M "$(git describe --tags --abbrev=0)" HEAD -- src/ResearchOutlineBuilder/Migrations

gh run list --workflow release.yml --limit 5
gh run view <run id> --log-failed
gh release view vX.Y.Z

dotnet tool install -g microsoft.sqlpackage
```

- The `--diff-filter=A` command lists new migrations.
- The `--diff-filter=M` command lists shipped migrations that were edited, which should print nothing except the model snapshot.

## Fallback: release.sh

Use it until the pipeline is built, or when GitHub Actions is down. It runs the same steps, asking in the terminal instead of through GitHub approvals. Details are in [Release with the script](DEPLOYMENT.md#release-with-the-script).

```bash
git checkout main && git pull
scripts/release.sh vX.Y.Z --dry-run
scripts/release.sh vX.Y.Z --notes docs/release-notes/vX.Y.Z.md
```

Needs `az login`, `gh auth login`, the .NET 10 SDK, and `docs/DEPLOYMENT.local.md`. It doesn't take the encrypted full backup. Before a release with migrations, note the time (the restore point), and export a BACPAC by hand if you want one.

## Setup reference

| Where | Name | What it is |
|---|---|---|
| Repo variable | `DEPLOY_TARGET` | `azure` (later `selfhost`) |
| Environment `production` | Required reviewer: you · **Prevent self-review: off** · Branches: `main` and `v*` tags | Gate 1 |
| ↳ secrets | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | OIDC sign-in (no password stored) |
| ↳ secrets | `RG`, `APP`, `SQL_SERVER`, `SQL_DB` | Resource names, as secrets so the public logs hide them |
| ↳ secret | `BACKUP_PASSPHRASE` | Encrypts full backups. **Also kept in your password manager.** |
| ↳ secret | `HEALTH_READY_KEY` | The key for `/health/ready`; the same value as the web app's `HealthChecks__ReadyKey` setting. To change it, set both. |
| Azure | Application Insights `research-outline-builder-insights`, workspace `research-outline-builder-logs` (30 days, 0.1 GB/day cap) | The app's `APPLICATIONINSIGHTS_CONNECTION_STRING` setting. A free Failure Anomalies alert emails on a rise in failed requests. |
| Environment `release-signoff` | Required reviewer: you · **Prevent self-review: off** · no secrets | Gate 2 |
| Azure | App registration + federated credential `repo:tristabug/research-outline-builder-app:environment:production` | Website Contributor on the web app, SQL Server Contributor on the SQL server |
| Required checks on `dev` and `main` | CI, Main branch guard (`main`), release notes check (`main`) | **No required approving reviews:** one person maintains this repo, and you can't approve your own pull request |
| Artifacts | `app-vX.Y.Z` (zip), `db-backup-vX.Y.Z` (encrypted, 90 days), `rollback-vX.Y.Z.sql` | |
