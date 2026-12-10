# Deployment

How the hosted app is set up and how to deploy a new version of it. For running the app on your own machine, see [Running Locally](../README.md#running-locally) in the README.

## Hosting

| Part | What it is |
|---|---|
| Web app | Azure App Service on Linux, .NET 10 runtime. "Always On" is off, so the app sleeps when idle and the first request after a while takes longer. |
| Sign-in | The app's own accounts (ASP.NET Core Identity), stored in the database. Before v1.1 the app had no login, so App Service authentication with Microsoft sign-in guarded the whole site; it was turned off at the v1.1 release on 2026-12-08 (see [Releasing v1.1](#releasing-v11-one-time-done-2026-12-08)). |
| Database | Azure SQL Database, serverless tier, with auto-pause on. After a while with no use the database pauses, and the first connection afterward waits for it to resume (about a minute). The app retries the connection during that time instead of showing the error page. |
| Connection string | Set on the web app under **Settings → Environment variables → Connection strings**, named `ResearchOutlineContext`. It overrides the one in `appsettings.json`. It's never stored in the repo. |
| Deploys | A zip of the published app, deployed by the [Release workflow](#release-with-the-github-pipeline) in GitHub Actions (from v1.3 on), or from a terminal with [`scripts/release.sh`](#release-with-the-script). Never automatically on a merge. |
| Health checks | `/health` (the app is running; never touches the database) and `/health/ready` (the database answers; only with the key in the `HealthChecks__ReadyKey` app setting, sent as an `X-Health-Key` header). From v1.2. |
| Diagnostics | Application Insights, through the `APPLICATIONINSIGHTS_CONNECTION_STRING` app setting: requests, errors, and warnings, kept 30 days in a Log Analytics workspace capped at 0.1 GB a day (inside the free allowance). An alert emails on an unusual rise in failed requests. From v1.2. |

The real resource names (resource group, web app, SQL server, database) aren't kept in this repo. Keep them in a local file, as described next.

## One-time setup

1. Install the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).
2. Sign in: `az login`.
3. Create `docs/DEPLOYMENT.local.md` with the real resource names in the block below. Files ending in `.local.md` are in `.gitignore`, so it can't be committed. Don't put passwords or connection strings in it.

   ```bash
   export RG="<resource group>"
   export APP="<web app name>"
   export SQL_SERVER="<SQL server name, without .database.windows.net>"
   export SQL_DB="<database name>"
   ```

Each time you deploy, paste that block into the terminal first. Every command below uses those variables. The commands have no comments on the same line, because zsh (the macOS terminal) passes a pasted `# comment` to the command as arguments. [**GET VARIABLES**](DEPLOYMENT.local.md#variables)

## Release with the GitHub pipeline

The usual way to release, from v1.3 on: the [Release workflow](../.github/workflows/release.yml) runs the same steps as the script in GitHub Actions, with two approvals instead of terminal prompts, an encrypted backup before any migration, and the rollback SQL attached to the Release. GitHub only offers it once the workflow is on `main`, which happens with the v1.2 release, so v1.2 itself is released with the script.

```bash
gh workflow run release.yml --ref main -f version=v1.3.0
gh run watch
```

Or **Actions → Release → Run workflow**. Every step, the two gates, and what to do when something goes wrong are in [the release cheat sheet](RELEASE_CHEATSHEET.md); why it works this way is in [the plan](RELEASE_PIPELINE_PLAN.md). The setup it needs (the Azure sign-in, the `production` and `release-signoff` environments, and their secrets) is in its [Setup reference](RELEASE_CHEATSHEET.md#setup-reference).

## Release with the script

The fallback, for when GitHub Actions is down, and the way v1.2 is released. It uses the same checks as the pipeline (`scripts/lib/`) but takes no encrypted backup: note the time before a release with migrations, as the restore point.


[`scripts/release.sh`](../scripts/release.sh) does a whole release in one run: the steps in [Deploy a new version](#deploy-a-new-version) and [Database migrations](#database-migrations) below, then the tag and the GitHub Release. Run it from `main` after the "Release vX.Y" pull request is merged:

```bash
git checkout main
git pull
scripts/release.sh v1.2.0 --dry-run
scripts/release.sh v1.2.0
```

It reads the resource names from `docs/DEPLOYMENT.local.md`, so there's no variables block to paste. It asks before each step that changes something outside your machine (press Enter to stop there), in this order:

1. **Checks:** you're on `main`, with nothing uncommitted, at the same commit as `origin/main`; the tag doesn't exist yet; the tools are installed; you're signed in to Azure (`az login`) and GitHub (`gh auth login`).
2. **Build and test:** a Release build, where any warning fails it, and the tests. A NuGet warning about a known vulnerability (NU1901 to NU1904) stops the release: update the package on `dev` first.
3. **Migrations,** only if the release adds any since the last tag. It prints the time (to restore to if a migration goes wrong), adds a firewall rule for your IP address, and checks that exactly the new migrations are pending on the hosted database. Then it applies them and removes the rule. If anything else is pending, it stops without applying anything.
4. **Deploy:** publishes and zips the app in a temporary folder, deploys it, and waits for the Log in page to answer.
5. **Your check:** it waits while you check the hosted app by hand (see the version's section below).
6. **Tag and Release:** tags `main`, pushes the tag, and creates the GitHub Release, named after the milestone (for example "v1.2.0: Change Log & Resource Details"). With `--notes <file>` it publishes the Release with those notes. Without it, it creates a **draft** that lists the milestone's issues, for you to finish and publish on GitHub.

`--dry-run` does the local steps (checks, build, tests, publish, zip) and prints the Azure and GitHub commands instead of running them. `--title` names the Release when there's no milestone, as for a patch release. Afterwards, add the version to `DEPLOYMENT.local.md`, and close the epic and the milestone (see [Releasing a version](../CONTRIBUTING.md#releasing-a-version)).

If it stops partway, nothing after that step has run, and the firewall rule is removed. The one step that can't wait is the deploy after the migrations (step 3 to step 4): if you stop between them, deploy soon, by running the script again or by hand.

## Deploy a new version
These are the steps the script runs, for doing it by hand. Deploy only from `main`, after a release merges `dev` into it, or after an urgent fix to the released version (see Branches in [CONTRIBUTING.md](../CONTRIBUTING.md#branches-main-and-dev)). Work merged into `dev` isn't deployed until it's released.

**1. Get the latest `main`.**

```bash
cd <path to>/research-outline-builder-app
git checkout main
git pull
git log --oneline -1
```

The last command shows the merge you're about to deploy.

**2. Check for new migrations.** If the merge added a migration under `src/ResearchOutlineBuilder/Migrations/`, the hosted database needs it too. Apply it before deploying (see [Database migrations](#database-migrations)), or the new code will expect tables or columns that aren't there yet.

**3. Publish a release build** to a folder outside the repo, so it can't be committed by mistake.

```bash
rm -rf ~/Desktop/rob-publish ~/Desktop/rob-publish.zip
dotnet publish src/ResearchOutlineBuilder -c Release -o ~/Desktop/rob-publish
```

It should finish with no errors. The project leaves the `appsettings.Development*.json` files out of the publish output, so `appsettings.json` should be the only settings file in the folder.

**4. Zip the folder's contents** (not the folder itself, or App Service won't find the app).

```bash
cd ~/Desktop/rob-publish && zip -rq ../rob-publish.zip . && cd -
```

**5. Deploy the zip.**

```bash
az webapp deploy \
  --resource-group "$RG" \
  --name "$APP" \
  --src-path ~/Desktop/rob-publish.zip \
  --type zip \
  --clean true
```

`--clean true` removes files from the last deploy that aren't in this one. The note that `az` "does not run build automation" is expected: the zip already holds a built app. Wait for it to report success; App Service restarts the app on its own.

**6. Confirm the deploy landed.**

```bash
az webapp log deployment list -g "$RG" -n "$APP" --query "[0].received_time" -o tsv
```

It should show the time you just deployed.

**7. Check the site.** Open it, log in, and load My Outlines and the Resource Library. If the database was paused, the first page takes up to a minute or two; it shouldn't show the error page.

## Releasing v1.1 (one time, done 2026-12-08)

**Done:** v1.1.0 was deployed this way on 2026-12-08. These steps are kept as a record, and for setting up another copy of the hosted app from a database made before v1.1.

v1.1 adds accounts, so its first deploy has extra steps around the usual ones. Do them in this order.

App Service authentication stays on until your own account exists, because **the first account registered takes over all the existing data** (the outlines and resources from before accounts). While it's on, only you can reach the Register page.

**1. Note the time.** Azure SQL keeps automatic backups, so if a migration goes wrong, the database can be restored to a moment before it (in the portal, the database's **Restore** button).

**2. Apply the v1.1 migrations** (`AddIdentity` and `AddOwners`) to the hosted database, as described in [Database migrations](#database-migrations). Run `dotnet ef migrations list` with the same `--project` and `--connection` first: those two should show as `(Pending)`, and nothing else should. The site keeps working on the old code in the meantime, since the migrations only add tables and empty columns.

**3. Deploy `main`**, following [Deploy a new version](#deploy-a-new-version) (step 2 is already done).

**4. Register your account.** Open the site and sign in with Microsoft as before, then choose **Register** in the app's navbar and create your account. My Outlines and the Resource Library should list all the existing outlines and resources: they're yours now.

**5. Turn off App Service authentication**, in the Azure portal. (`az webapp auth update --enabled false` was rejected with *Bad Request* on 2026-12-08, so use the portal.)

1. Open the web app, then **Settings → Authentication**.
2. Under **Authentication settings**, choose **Edit** next to App Service authentication.
3. Set **App Service authentication** to **Disabled**, and save.

This leaves the Microsoft sign-in settings in place, only off, so it can be turned back on the same way. Check it from the terminal; it should print `false`:

```bash
az webapp auth show -g "$RG" -n "$APP" --query enabled -o tsv
```

**6. Check it signed out.** In a private browser window, open the site: it should go straight to the app's Log in page, with no Microsoft sign-in first. Log in with your account and check your data is there. From now on anyone with the link can register, and their account starts empty.

**7. Keep the app's logs,** so an error page's reference can be looked up later. This keeps 3 days of the app's output, up to 100 MB (see [Watching the logs](#watching-the-logs)):

```bash
az webapp log config -g "$RG" -n "$APP" --docker-container-logging filesystem
```

**8. Update `docs/DEPLOYMENT.local.md`:** the Sign-in row, which account owns the hosted data, and that container logging is on.

## Releasing v1.2

v1.2 adds the change log and the Resource Details page, plus the health checks and Application Insights. It's an ordinary deploy with migrations, released with [the script](#release-with-the-script). Its two new app settings, `HealthChecks__ReadyKey` and `APPLICATIONINSIGHTS_CONNECTION_STRING`, are already set (2026-12-10), so there's nothing to do in the portal besides the firewall rule for the migrations.

**1. Note the time.** If a migration goes wrong, the database can be restored to a moment before it (in the portal, the database's **Restore** button).

**2. Apply the v1.2 migrations** to the hosted database, as described in [Database migrations](#database-migrations). `dotnet ef migrations list` should show exactly these two as `(Pending)`:

- `AddChangeLog`: adds the three change log tables (ResourceChange, ResourceChangeField, ResourceChangeUsage). They start empty.
- `AddCreatedChanges`: gives every existing resource its history: one **Created** entry each, dated the resource's own DateCreated, with no sections. It runs once, so nothing else is needed on deploy day.

Deploy right after (step 3). Until the new code is running, deleting an account fails with an error page and deletes nothing: v1.1's code doesn't know it has to delete the change log first, and the database refuses to delete a resource that has one. Everything else keeps working on the old code.

**3. Deploy `main`**, following [Deploy a new version](#deploy-a-new-version) (step 2 is already done).

**4. Check the change log and Resource Details on the hosted app.** Log in and open the Resource Library:

- Each row has **View**, **Edit**, and **Archive** (or **Restore** on the Archived tab) under **Actions**
- **View** on any resource opens Resource Details, at `/resources/{id}`, with its fields, where it's used, and a **Created** entry dated when it was created
- Edit a field and save: you're back on Resource Details, and the newest entry is **Edited**, with the field's label and its old and new values. Change it back the same way if you like: that's another Edited entry, since the log only adds
- The **Privacy** page (footer) describes what the app stores, including the new **Diagnostics** section
- `/health` answers `Healthy`. The script's smoke test also checks `/health/ready` with the key, so it printed "the app reaches its database"
- In the portal, Application Insights → **Live metrics** shows requests while you click around

**5. Update `docs/DEPLOYMENT.local.md`:** add v1.2.0 to the Releases table.

## Watching the logs

```bash
az webapp log tail -g "$RG" -n "$APP"
```

When the database is resuming, lines like *"A transient exception occurred during execution. The operation will be retried after …"* are expected: that's the app waiting for it. Press Ctrl+C to stop.

**Finding an error page's reference.** The 500 and 503 error pages show a reference, like `00-4bf92f…-00`. The app logs each of those errors once, with the same reference and the full error:

```
Error 500 on GET /outlines/3. Reference: 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00
```

While it's happening, it shows in `az webapp log tail`. For one that already happened, container logging has to be on (step 7 of [Releasing v1.1](#releasing-v11-one-time-done-2026-12-08)); then download the recent logs and search them for the reference:

```bash
az webapp log download -g "$RG" -n "$APP" --log-file ~/Desktop/rob-logs.zip
unzip -oq ~/Desktop/rob-logs.zip -d ~/Desktop/rob-logs && grep -r "<reference>" ~/Desktop/rob-logs
```

Delete the downloaded logs when you're done: they hold the full error details the page leaves out.

## Checking the database

```bash
az sql db show -g "$RG" -s "$SQL_SERVER" -n "$SQL_DB" --query status -o tsv
```

It prints `Paused`, `Resuming`, or `Online`.

To test the auto-pause retry, leave the site unused until the status is `Paused`, then load a page. Starting the app doesn't touch the database, so a fresh deploy doesn't wake it.

## Database migrations

The app doesn't apply migrations when it starts. To apply new ones to the hosted database, run the EF Core tools from your machine against it:

1. In the Azure portal, under the SQL server's **Security → Networking**, add your current IP address to the firewall rules, and save.
2. Read the hosted connection string from the web app into a variable. It's never shown on screen or saved in a file:

   ```bash
   CONN=$(az webapp config connection-string list -g "$RG" -n "$APP" --query "[?name=='ResearchOutlineContext'].value | [0]" -o tsv)
   ```

3. List the migrations. The new ones show `(Pending)`; check they're the ones you expect. If the database was paused, the first try logs error **40613** while it wakes up, then carries on.

   ```bash
   dotnet ef migrations list --project src/ResearchOutlineBuilder --connection "$CONN"
   ```

4. Apply them. It ends with `Done.`; list them again to check none are pending.

   ```bash
   dotnet ef database update --project src/ResearchOutlineBuilder --connection "$CONN"
   ```

5. Clean up: `unset CONN`, and remove your IP address from the firewall rules (in the portal, or with `az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n "<rule name>"`).

## If something goes wrong

- **Error page right after a deploy:** watch the logs while you load a page to see the exception, or look up the page's reference (see [Watching the logs](#watching-the-logs)).
- **"The database isn't available right now" (503):** the database didn't answer even after the app waited about 2 minutes. Check its status (see [Checking the database](#checking-the-database)); if it's `Resuming`, wait and reload. If it stays unavailable, check [Azure status](https://azure.status.microsoft/) and the database in the portal.
- **A deploy broke the site:** check out the last good commit, then publish, zip, and deploy it the same way.
- **The deploy command fails with a sign-in error:** run `az login` again.
- **Locked out of the app** ("Too many wrong passwords"): wait 5 minutes and log in with the right password. There's no password reset, since the app can't send email, so keep your password somewhere safe.
