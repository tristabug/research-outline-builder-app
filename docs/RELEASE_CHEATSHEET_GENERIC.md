# Release Pipeline Cheat Sheet (generic)

A checklist for setting up and running releases for a web app whose code lives on GitHub. It works for any language, framework, database, or host. To use it in a new project, copy this file, fill in [This project's values](#this-projects-values), and tick the boxes as you go.

For a filled-in example, see [RELEASE_CHEATSHEET.md](RELEASE_CHEATSHEET.md), the version for Research Outline Builder (ASP.NET Core, EF Core, Azure).

## Contents

- [The rules](#the-rules)
- [The pipeline at a glance](#the-pipeline-at-a-glance)
- [This project's values](#this-projects-values)
- [One-time setup](#one-time-setup)
- [Every release](#every-release)
- [Hotfix](#hotfix)
- [When something goes wrong](#when-something-goes-wrong)
- [Migrations](#migrations)
- [Backups](#backups)
- [Release notes](#release-notes)
- [Security](#security)
- [Gotchas](#gotchas)
- [Moving to another host](#moving-to-another-host)

## The rules

1. **Nothing merges unless it's built and tested.** CI runs on every pull request, and it's a required check.
2. **Build once, deploy that build.** What reaches production is the exact artifact that passed the tests, not a rebuild.
3. **Releases run in the pipeline, not on a laptop.** A script on your machine is only the fallback.
4. **A person approves everything that changes something live,** and GitHub records who and when.
5. **Back up before every migration.** There's always a way back, and it's written down before it's needed.
6. **Tag only what's verified.** The tag and the Release come last, after sign-off.
7. **Only the deploy steps depend on the host.** Moving host means replacing those steps, not the pipeline.
8. **No secrets in the repo, and no secrets in the logs.**

## The pipeline at a glance

```
Pull request ──► CI: build · test · lint · vulnerable packages ──► merge
                                                                    │
Run "Release" (button, with the version) ◄──────────────────────────┘
  1. Prepare     checks · find new migrations · build · test · package (once)
  ⏸ Gate 1      approve the release
  2. Back up     restore point always; full backup if there are migrations
  3. Migrate     only if there are migrations; pending must match git
  4. Deploy      the package from step 1
  5. Smoke test  health endpoint + one real page, with a generous timeout
  ⏸ Gate 2      check the live app by hand, then approve
  6. Tag + Release   tag vX.Y.Z · publish the notes · attach the rollback script
```

## This project's values

Fill these in at the start. Everything else in this sheet refers to them.

| What | Value |
|---|---|
| Branches | Work branch: `____` · Release branch: `____` (for example `dev` → `main`) |
| Build command | `____` |
| Test command | `____` |
| Package (what gets deployed) | `____` (zip, container image, static folder) |
| Migration tool | `____` (EF Core, Prisma, Flyway, Alembic, Rails, none) |
| Database | `____` |
| Host | `____` (one setting chooses it, e.g. `DEPLOY_TARGET`) |
| Health endpoints | Running: `____` · Ready (checks the database): `____` |
| Pages to check at Gate 2 | `____` |
| Repo visibility | Public / Private (changes [Security](#security)) |
| Where the fallback script lives | `____` |
| Where private values live | `____` (a gitignored file, e.g. `*.local.md`) |

## One-time setup

### Phase 1: CI (do first; it's quick and useful by itself)

- [ ] `ci.yml` on pull requests into the work and release branches: restore, build with **warnings as errors**, test, and a **vulnerable-package check**
- [ ] Make CI a **required check** on both branches (branch protection or rulesets)
- [ ] **Solo project:** don't require approving reviews. GitHub doesn't let you approve your own pull request, so the automated checks are the gate. **Team:** require at least one approving review.
- [ ] `dependabot.yml` for your package manager **and** `github-actions`, weekly, with pull requests into the work branch
- [ ] Pin third-party actions to a **commit SHA**, not a tag
- [ ] Every workflow sets `permissions:` to the least it needs (start from `permissions: {}`)
- [ ] Release notes template, plus a CI check on release pull requests (see [Release notes](#release-notes))

### Phase 2: The release pipeline

App:

- [ ] Two health endpoints: **running** (no database, safe for uptime monitors) and **ready** (checks the database; only the pipeline calls it)
- [ ] Error monitoring with an alert (most hosts have a free tier)

Host and access:

- [ ] Sign-in from GitHub to the host with **OIDC** (no stored password), trusting only `repo:<owner>/<repo>:environment:production`
- [ ] That identity has the **least** access needed: deploy the app, manage the database's firewall, and nothing across the whole account

GitHub:

- [ ] Environment `production`: you as required reviewer, deploys only from the release branch, and holds the secrets
- [ ] Environment `release-signoff`: you as required reviewer, no secrets
- [ ] **Solo project:** leave **Prevent self-review** off on both environments so you can approve your own runs. **Team:** turn it on, so whoever started a release can't approve it.
- [ ] Host resource names and IDs stored as **secrets** if the repo is public (secrets are hidden in logs; variables aren't)

Pipeline:

- [ ] Logic the fallback script and the workflow both use lives in `scripts/lib/`, called by both
- [ ] Host-specific steps in `.github/actions/target-<host>/{backup,migrate,deploy}`, each with the same inputs and outputs
- [ ] `release.yml`: `workflow_dispatch` with a `version` input and a `dry_run` input; `concurrency` set so only one release runs at a time
- [ ] Each step writes to the **job summary**: version, commit, migrations, restore point, backup name, and what to do if the next step fails

### Before relying on it

- [ ] A pull request that breaks the build is blocked (test it on purpose)
- [ ] A `dry_run` reaches Gate 1 cleanly
- [ ] The first real run is a **small release**, with the fallback script ready
- [ ] A **restore drill** passes: restore the latest backup somewhere safe, point the app at it, and check the data

## Every release

### Before

- [ ] Every issue in the milestone is closed
- [ ] The release pull request (work branch → release branch) includes the README updates and **the release notes file**
- [ ] CI is green, including the release notes check
- [ ] If there are migrations: read them again. Are they [expand/contract](#migrations)? Does the old code still run against the new schema?
- [ ] Merge with a **merge commit** if both branches must keep the same history

### Run it

- [ ] **Actions → Release → Run workflow**, from the release branch, with version `vX.Y.Z`
- [ ] **Gate 1:** read the job summary (the commit, the migrations found, the tests passed), then approve
- [ ] Watch steps 2 to 5. Note the restore point and the backup name from the summary.
- [ ] **Gate 2:** check the live app (see your list in [This project's values](#this-projects-values), plus this version's new features), then approve
- [ ] Check that the Release is published and its notes look right

### After

- [ ] Watch errors and logs for the first hour
- [ ] Record the version in your private release log (version, date, restore point)
- [ ] Close the milestone and the epic, and link the Release
- [ ] Merge the release branch back into the work branch if a hotfix went into it

## Hotfix

1. Branch from the **release branch**, fix it, and open a pull request into the release branch, labeled `hotfix`, with a short notes file for `vX.Y.Z+1`.
2. CI and the notes check pass, then merge.
3. Run the release pipeline with the patch version. It's the same gates and the same backups.
4. Merge the release branch into the work branch so the fix isn't lost.

## When something goes wrong

| What happened | What to do |
|---|---|
| A step before Gate 1 failed | Nothing live changed. Fix it and run again. |
| The backup failed | Nothing live changed. **Don't migrate without a backup.** Fix it and run again. |
| A migration failed partway | Stop. Check what was applied. Restore from the backup (below) if the schema is half-changed. |
| The migration succeeded and the deploy failed | The new schema is live with the old code. Run again soon (migrations already applied are skipped) or roll back. |
| The smoke test failed | Check the logs first: was it just a cold start? If it's broken, deploy the previous version. |
| You found a problem at Gate 2 | Reject Gate 2, so no tag or Release is created. Then roll back (below). |
| A problem found after the release | Use the table below. |

**Choosing a way back:**

| Situation | Way back |
|---|---|
| The code is broken but the schema is fine | Deploy the previous version: the pipeline on the previous tag, or the fallback script |
| A migration went wrong, and data written since doesn't matter | Restore to the **restore point** (or the **full backup** if it's past the point-in-time window) |
| A migration went wrong, and data written since **does** matter | Run the **rollback script** (it undoes the schema and keeps other data; first check what it drops), then deploy the previous version |

## Migrations

- **How the pipeline knows a release has migrations:**
  1. **Git:** migration files **added** since the last tag (`git diff --name-only --diff-filter=A <last tag> HEAD -- <migrations folder>`)
  2. **The database:** the migrations pending on it must **exactly** match the list from git, or the release stops
- **Never edit a migration that has shipped.** The pipeline should fail if one changed since the last tag, except for the model snapshot file, if your tool has one.
- **Expand/contract:** add new columns and tables in one release, and remove the old ones in a later release. Then the old code works against the new schema, so rolling back code doesn't force rolling back the database.
- **Run migrations as their own step,** before the deploy, from a migration bundle or script built in step 1, not when the app starts.
- **Make the rollback script in step 1** (most tools can generate the "down" SQL from the new migration back to the previous one) and attach it to the run and the Release.

## Backups

| Layer | When | Cost to check |
|---|---|---|
| **Restore point:** the exact UTC time before migrating, for the host's point-in-time restore | Every release | Usually free within the default retention |
| **Rollback script:** undoes this release's migrations | Releases with migrations | Free |
| **Full backup:** the whole database (schema and data) | Releases with migrations | Depends where it's kept (see below) |

- **Where full backups go:** a copy of the database on the host is the fastest to switch to, but you usually pay for it. A backup file stored as a **GitHub Actions artifact** is free on public repos (kept up to 90 days). Download it to keep it longer.
- **Encrypt backups** before uploading them anywhere others can read (on public repos, anyone signed in can download artifacts): `gpg --symmetric --cipher-algo AES256`. Keep the passphrase in a secret **and** in your password manager.
- **Restoring on a managed host usually creates a new database:** point the app at it, check it, then delete the broken one.
- **Drill:** restore a backup once after setting up, then once a year. A backup that has never been restored isn't known to work.

## Release notes

- **Written in the release pull request,** as `docs/release-notes/vX.Y.Z.md`, from a fixed template
- **The template's sections:** a one-sentence summary · What's new · Fixed · Upgrading (required when there are migrations or settings changes) · Not included yet · Full list links (milestone, pull request, compare)
- **The rules:** written for people who use the app, one bullet per change with its issue numbers, the app's own words, full URLs, and nothing private
- **A CI check** on release pull requests: the file exists, its version matches, the required headings are there, and there's an Upgrading section if there are migrations
- **The pipeline publishes the file as it is.** A missing file means a draft Release instead.
- **Operations details** (restore point, backup name) go in the job summary, not the public notes

## Security

- **OIDC, not stored passwords,** to sign in to the host. Trust only the `production` environment of this repo.
- **Least access:** narrow roles on single resources, never owner or contributor across the whole account
- **Public repos:** workflow files, **logs**, and **artifacts** can be seen by others
  - resource names and IDs → secrets (hidden in logs)
  - connection strings read at run time → `echo "::add-mask::$VALUE"` before using them
  - backups → encrypted
- **`permissions:`** in every workflow. Give `id-token: write` only to jobs that sign in to the host.
- **Pin actions to a SHA,** and let Dependabot update them
- **Self-hosted runners on a public repo:** only for jobs in a protected environment. Run CI on GitHub's runners, and require approval for workflows from fork pull requests.
- **Never** echo secrets, upload `.env` files, or put real values in docs. Use a gitignored `*.local.md` instead.

## Gotchas

- `actions/checkout` fetches **no history or tags** by default. Use `fetch-depth: 0` for anything that uses `git describe` or diffs against the last tag.
- **No previous tag** (the first release): treat every migration as new, and let the database check decide.
- **Cold starts:** sleeping apps and serverless databases can take minutes to answer. Give the smoke test a long timeout and retries, not a single try.
- **Uptime monitors on a "ready" endpoint keep a serverless database awake,** which costs money. Point monitors at the "running" endpoint.
- **`uses:` can't contain expressions,** so a host can't be chosen by name. Instead, give each step one `if:` per host.
- **Firewall rules for the runner:** add the runner's IP, then remove it in a step that always runs (`if: always()`).
- **Environment approvals pause the run** (for up to 30 days). Someone has to be around to approve.
- **Squash-merging the release pull request** rewrites history, so the two branches drift apart. Use a merge commit if both must match.
- **A tag pushed before verification** stays there after a failed release. Create the tag last.

## Moving to another host

Only the three host-specific steps change. Each takes and gives back the same values:

| Step | Takes | Gives back | Managed host (e.g. Azure, AWS) | Self-hosted Linux server |
|---|---|---|---|---|
| **backup** | version, whether there are migrations | `restore_point`, `backup_id` | Note the time for point-in-time restore; export a full backup → encrypt → artifact | `BACKUP DATABASE` / `pg_dump` → encrypt → copy off the server |
| **migrate** | migration bundle, migration list | migrations applied | Temporary firewall rule for the runner, then run the bundle | Run the bundle against the local database |
| **deploy** | package, version | `app_url` | The host's deploy command | Unpack to `releases/<version>/`, switch the `current` symlink, restart the service (rolling back means switching the symlink back) |

**Self-hosting checklist:** a service manager (systemd) or containers · a reverse proxy with automatic HTTPS (Caddy) · a tunnel so no ports are open (Cloudflare Tunnel) · scheduled backups plus a copy off the server · OS updates · uptime monitoring · a self-hosted runner used only by `production` jobs. Keep the old host until one release has passed on the new one.
