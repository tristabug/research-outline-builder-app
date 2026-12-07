# Deployment

How the hosted app is set up and how to deploy a new version of it. For running the app on your own machine, see [Running Locally](../README.md#running-locally) in the README.

## Hosting

| Part | What it is |
|---|---|
| Web app | Azure App Service on Linux, .NET 10 runtime. "Always On" is off, so the app sleeps when idle and the first request after a while takes longer. |
| Sign-in | App Service authentication with Microsoft sign-in, in front of the whole site. The app itself has no login yet (see the v1.1 milestone). |
| Database | Azure SQL Database, serverless tier, with auto-pause on. After a while with no use the database pauses, and the first connection afterward waits for it to resume (about a minute). The app retries the connection during that time instead of showing the error page. |
| Connection string | Set on the web app under **Settings → Environment variables → Connection strings**, named `ResearchOutlineContext`. It overrides the one in `appsettings.json`. It's never stored in the repo. |
| Deploys | By hand, from a Mac or Linux terminal, as a zip of the published app. There's no automatic deploy from GitHub. |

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

Each time you deploy, paste that block into the terminal first. Every command below uses those variables. [**GET VARIABLES**](DEPLOYMENT.local.md#variables)

## Deploy a new version
Deploy only from `main`, after a release merges `dev` into it, or after an urgent fix to the released version (see Branches in [CONTRIBUTING.md](../CONTRIBUTING.md#branches-main-and-dev)). Work merged into `dev` isn't deployed until it's released.

**1. Get the latest `main`.**

```bash
cd <path to>/research-outline-builder-app
git checkout main
git pull
git log --oneline -1          # the merge you mean to deploy
```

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

**7. Check the site.** Open it, sign in, and load My Outlines and the Resource Library. If the database was paused, the first page takes up to a minute or two; it shouldn't show the error page.

## Watching the logs

```bash
az webapp log tail -g "$RG" -n "$APP"
```

When the database is resuming, lines like *"A transient exception occurred during execution. The operation will be retried after …"* are expected: that's the app waiting for it. Press Ctrl+C to stop.

## Checking the database

```bash
# Paused, Resuming, or Online
az sql db show -g "$RG" -s "$SQL_SERVER" -n "$SQL_DB" --query status -o tsv
```

To test the auto-pause retry, leave the site unused until the status is `Paused`, then load a page. Starting the app doesn't touch the database, so a fresh deploy doesn't wake it.

## Database migrations

The app doesn't apply migrations when it starts. To apply new ones to the hosted database, run the EF Core tools from your machine against it:

1. In the Azure portal, under the SQL server's **Security → Networking**, add your current IP address to the firewall rules, and save.
2. Run the migration, passing the hosted connection string (copy it from the web app's connection strings; don't save it in a file):

   ```bash
   dotnet ef database update \
     --project src/ResearchOutlineBuilder \
     --connection "<hosted connection string>"
   ```

3. Remove your IP address from the firewall rules when you're done.

## If something goes wrong

- **Error page right after a deploy:** watch the logs while you load a page to see the exception.
- **A deploy broke the site:** check out the last good commit, then publish, zip, and deploy it the same way.
- **The deploy command fails with a sign-in error:** run `az login` again.
