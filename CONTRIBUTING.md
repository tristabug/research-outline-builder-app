# Contributing

How work on Research Outline Builder is planned, tracked, and shipped. For what the app does and how to run it, see the [README](README.md).

## Where to look

| What | Where |
|---|---|
| What's being worked on now | [Sprint Board](https://github.com/users/tristabug/projects/6/views/2) |
| What's planned but not scheduled | [Backlog](https://github.com/users/tristabug/projects/6/views/3) |
| How far along each version is | [Milestone Progress](https://github.com/users/tristabug/projects/6/views/4) and the [Milestones](https://github.com/tristabug/research-outline-builder-app/milestones) page |
| What has shipped | [Releases](https://github.com/tristabug/research-outline-builder-app/releases) |

## Branches: main and dev

| Branch | What it holds |
|---|---|
| `main` | The **released** app: what's deployed, what someone gets when they clone the repo, and what GitHub shows on the repo's page. It only changes at a release (or for an urgent fix to the released version). It's the repo's default branch. |
| `dev` | Finished, merged work that **hasn't been released yet**. Every issue's branch starts from `dev`, and every pull request goes into `dev`, docs included. |

- **Each issue:** branch from an up-to-date `dev` (`git checkout dev && git pull`), and open the pull request into `dev` (`gh pr create --base dev`, or choose `dev` as the base branch on GitHub).
- **A release** merges `dev` into `main` (see [Releasing a version](#releasing-a-version)). That's how work reaches `main`, and only then is it deployed.
- **An urgent fix to the released version:** branch from `main`, open the pull request into `main` with the **`hotfix`** label (until the first release, merge it with the [bypass](#main-branch-guard)), release it as a patch (for example v1.1.1) and deploy it, then merge `main` into `dev` so `dev` has the fix too.
- **Grading hold (ended 2026-12-08):** `main` was the version submitted for a class until it was graded on 2026-12-08, so nothing went into `main` before then. Releases and fixes can go into `main` again.

The [Main branch guard](#main-branch-guard) check fails any other pull request into `main`, since GitHub's **New pull request** page and `gh pr create` both default to `main`. If it fails, edit the pull request and change its base branch to `dev`.

"Closes #N" works for pull requests into `dev` through the [Dev branch issues](#dev-branch-issues-action) action. GitHub itself only links a pull request to the issue it closes when the pull request targets the default branch, so the action does it instead: it links the pull request to the issue (shown in the issue's **Development** section and the card's **Linked pull requests**), moves the issue to In Review, and closes it on merge. Creating the branch from the issue (**Development → Create a branch**, or `gh issue develop`) isn't needed: it links only the branch, not the pull request.

## How the work is organized

```
Version (milestone), e.g. v1.1
 └─ Sprints (2 weeks each), e.g. Sprint 1, Sprint 2
     └─ Issues (one branch and one pull request each)
```

| Term | What it means in this repo | Where it lives on GitHub |
|---|---|---|
| **Version** | A usable release of the app that adds one meaningful feature, such as "v1.1: Accounts & Login". Versions are done in order. | A **milestone** while it's being built; a **tag and Release** once it ships |
| **Epic** | The working record for one version; each version has one. Before the version is planned, it holds the goal, rough scope, and size estimate. Once planned, it also holds the design, the plan, and every decision made along the way, and is updated as the work goes. It stays open until the version is released. | An issue with the `epic` label in that version's milestone, with the version's issues as its **sub-issues** |
| **Sprint** | Two weeks of work toward the current version, with a goal. Sprints are numbered across the whole project (Sprint 3 follows Sprint 2, even in a new version). | The **Sprint** field on the project. Sprints have no fixed dates. |
| **Issue** | One piece of work small enough for a single pull request, with tasks and a "Done when" check. | An issue in the version's milestone, with its Sprint set |
| **Backlog** | Everything planned that isn't in a sprint yet: epics and new ideas. | Issues with no Sprint set (the Backlog view) |
| **Status** | Where an issue is right now: Todo, In Progress, In Review, or Done. | The **Status** field; the columns on the Sprint Board |

Only the next version is planned in detail. Later versions stay as epics until it's their turn, so their plans can change as the app changes.

## Version to version: release planning

When the current version ships (or is close to shipping), plan the next one:

1. Open the next milestone's epic and turn its scope into issues, using the [issue format](#issue-format) below.
2. Put each issue in the milestone, add it as a **sub-issue of the epic** (on the epic, **Create sub-issue** or **Add existing issue**), and note any "Depends on #N". New issues are added to the project automatically (see [Project automation](#project-automation)).
3. Add new options to the project's **Sprint** field (for example Sprint 3, Sprint 4). Each option's description holds "2 weeks" and the sprint's goal.
4. Give each issue a Sprint and set its Status to Todo. In the table view, drag the issues into the order they should be done.
5. Update the epic's description with what planning decided, under these headings:
   - **Design:** how the version works and why, including options considered and turned down
   - **Plan:** the issues in order, with what each depends on
   - **Decisions log:** one dated line per decision, newest last
   - **Open questions:** anything still to be decided
   - **Done when:** every sub-issue closed and merged, the version tested on the hosted app, and the Release published

   Leave the epic open. It's the version's working record until it ships.

## Each sprint

1. **Sprint planning.** Start the sprint: **Actions → Start next sprint → Run workflow** (leave the sprint empty to start the one after the current sprint). It sets the `CURRENT_SPRINT` repo variable, which the [Set current sprint](#set-current-sprint-action) action uses; see [Start next sprint](#start-next-sprint). The next sprint has to exist in the project's **Sprint** field first. Read the sprint's issues and update any tasks or "Done when" checks that no longer fit. If an issue is too big for one pull request, split it into sub-issues: they're added to the project automatically, but set each one's Sprint and milestone by hand, and do the pull requests on the sub-issues. Add the **Sub-issues progress** field to the Sprint Board to see the parent's progress. If the sprint holds too much for two weeks, move the last issues to the next sprint.
2. **Work one issue at a time,** following [the steps for one issue](#the-steps-for-one-issue). When a decision is made or changed while building, such as a different design or a dropped task, add it to the epic's **Decisions log** and update its Design or Plan to match.
3. **Sprint review and retrospective.** Post a project status update (on the project page, **Add status update**) covering what got done, what didn't and why, and one thing to do differently next sprint.

## The steps for one issue

1. **Start.** Move the issue to **In Progress**. If it has no Sprint yet (for example, work outside a version), the [Set current sprint](#set-current-sprint-action) action gives it the current one within about 15 minutes (right away once its pull request opens). Then create a branch from an up-to-date `dev` (see [Branches](#branches-main-and-dev)), named `<type>/<short-description>` (for example `feat/resource-details` or `docs/prototype-readme`).
2. **Commit.** Use [Conventional Commits](https://www.conventionalcommits.org/): `type(scope): description`, for example `feat(resources): add Resource Details page`. Types used here: `feat`, `fix`, `docs`, `test`, `refactor`, `style`, `chore`.
3. **Open a pull request into `dev`.** Use the [pull request format](#pull-request-format) below and assign it to yourself. Tick the issue's task checkboxes for the work the pull request completes. The pull request is linked to the issue's **Development** section and the issue moves to **In Review** (the [Dev branch issues](#dev-branch-issues-action) action does both). If the link is missing (for example, "Closes #N" was left out), add "Closes #N" to the description, or link it by hand: on the issue, click the gear next to **Development** and select the pull request. Linking a pull request to an issue that's **already closed** moves it back to In Review (the project's **Pull request linked to issue** workflow does that even for closed issues), so set its Status back to Done afterward. The action never links to closed issues or from merged pull requests, for that reason.
4. **Review and merge.** Check the "How I tested" list, then merge the pull request into `dev`. "Closes #N" closes the issue (through the [Dev branch issues](#dev-branch-issues-action) action), which moves it to **Done**. The change reaches `main` at the next release.

### Issue templates and labels

Every issue starts from a template (**New issue** offers no blank issue). The templates live in [`.github/ISSUE_TEMPLATE/`](.github/ISSUE_TEMPLATE/) and pre-fill the [issue format](#issue-format):

| Template | Label it applies | Use it for |
|---|---|---|
| Milestone issue (part of a version) | none: add a type label | One piece of a planned version's work |
| Bug | `bug` | Something in the app isn't working |
| Enhancement | `enhancement` | A new feature or an improvement |
| Documentation | `documentation` | A change to the README, CONTRIBUTING, or `docs/` only |
| Chore | `chore` | Tooling, cleanup, dependency updates, repo and project settings |
| Epic (one per version) | `epic` | A version's working record (see [How the work is organized](#how-the-work-is-organized)) |

The four type labels (`bug`, `enhancement`, `documentation`, `chore`) can go on any issue, inside a version or outside one: give every issue at least one. They matter most for work outside a version, which has no milestone or epic, so its label is how it's sorted and found.

The **`hotfix`** label goes on a pull request, not an issue: it marks an urgent fix to the released version, the only pull request besides a release that may go into `main` (see [Branches](#branches-main-and-dev)).

### Issue format

```
Part X of N of vX.Y · **SDLC phase:** implementation

Depends on #N

## Goal
One or two sentences on what this issue delivers.

## Tasks
- [ ] Each piece of work, small enough to tick off
- [ ] Docs: which doc and section to create or update, and what changes

## Notes            (optional)
Risks, decisions, or things to watch for.

## Done when
- A check anyone can run to confirm the issue is finished
```

Never write the sprint in an issue's description. The issue's **Sprint** field on the project is the only record of its sprint, so moving an issue to another sprint, or back to the Backlog, never leaves its description out of date.

Every issue has a **Docs** task. Documentation is updated in the same pull request as the change it describes, so the docs always match what the app does: the README for pages, data, setup, and tests; `docs/DEPLOYMENT.md` for hosting and deploys; this file for how work is done. If a change needs no doc update, the task says so ("Docs: none needed") rather than being left out. Details that shouldn't be public, such as real Azure resource names or account emails, still get written down, but in a local file ending in `.local.md` (for example `docs/DEPLOYMENT.local.md`). Those files are in `.gitignore` and never committed.

### Pull request format

```
## Summary
What changed and why, linked to the README's Pages & Data plan where it applies.

## How I tested
- [x] `dotnet build`: 0 errors, 0 warnings
- [x] `dotnet test`: all pass
- [x] Each manual check, with what happened
- [x] Docs updated: which files and sections (or "none needed")

Closes #N
```

## Changing a resource

Every change to a resource is recorded in its change log (see the README's Pages & Data). An action that changes a resource calls `ChangeLog` (`Created`, `Edited`, `Archived`, or `Restored`) just before `SaveChanges`, so the change is saved with it, and joins the list in `ChangeLogGuardTests`. That test fails if a form post on the Resource controller isn't on the list, or if an action on it doesn't add exactly one change. Never edit or delete change log rows: they're add-only (only deleting an account removes them).

## Errors in the app

Error pages are handled once, for the whole app (see Program.cs, `ErrorController`, and `Models/ErrorPages.cs`). In a controller or page, return `NotFound()`, `BadRequest()`, and the like, with no view of their own: the styled error page is drawn for them, with the right status code. Never build an error view by hand.

- **Someone else's record** returns `NotFound()`, exactly like a record that doesn't exist (see the access rules in the README).
- **To change what an error says, or add a status code,** edit the list in `Models/ErrorPages.cs`: one line per code.
- **Never show error details** (exception messages or stack traces) on a page. The 500 and 503 pages show only a reference to find the error in the logs.
- **Don't catch an exception just to log it.** A crash is logged once, by the error page, with the reference it shows; catch only what you can handle (like a duplicate save that gets a friendly message).
- **The error page reads no data.** While it's drawn for a crash, the sign-in check and the data takeover skip the database, since the crash may be the database itself. Keep it that way: no database reads in `ErrorController`, its view, or the layout.

## Releasing a version

When every issue in the milestone is closed:

1. Update the README's **Status** and **Backlog** sections and any screenshots (a pull request into `dev`, like any other change).
2. Open a pull request from `dev` into `main` titled "Release vX.Y", listing the issues in the release, with the release notes in `docs/release-notes/vX.Y.Z.md`, written from [the template](docs/release-notes/TEMPLATE.md) (the [release notes check](#checks-on-pull-requests) fails without them). Merge it with **Create a merge commit**, not squash or rebase, so `dev` and `main` keep the same history.
3. Run the **Release** workflow on `main` with the version (see [Release with the GitHub pipeline](docs/DEPLOYMENT.md#release-with-the-github-pipeline)). It deploys `main`, waits while you test the version on the hosted app, then tags `main` and publishes the GitHub Release from the notes.
4. `scripts/release.sh vX.Y.Z --notes docs/release-notes/vX.Y.Z.md` does the same from a terminal: the fallback, and how v1.2 is released (see [Release with the script](docs/DEPLOYMENT.md#release-with-the-script)).
5. Close the epic once every sub-issue is closed and merged, the version passes its checks on the hosted app, and the Release is published. Add a final comment linking the Release.
6. Close the milestone.

Versions follow [semantic versioning](https://semver.org/): the minor number goes up for a new feature (v1.1 to v1.2), the patch number for fixes only (v1.1.0 to v1.1.1), and the major number for big changes (v2.0, v3.0).

## Work outside a version

Every change is tracked on the board, so every change starts as an issue, even a small docs fix or a settings change, and its pull request says "Closes #N".

Work that isn't part of a version's plan (a bug, a docs fix, a chore, a small improvement):

- **Label:** create it from the matching template, which applies its type label.
- **No epic, no milestone,** unless it's specific to a version's work (then make it a sub-issue of that version's epic) or has to ship with a particular version (for example, a bug that blocks its release). Milestones stay a measure of one version's feature.
- **Sprint:** none until it's started, so it waits in the Backlog view under **No milestone**. When you start it (move it to In Progress, or open its pull request), the [Set current sprint](#set-current-sprint-action) action gives it the current sprint, so the sprint records everything done in it. A bug that blocks the current sprint can be added to that sprint right away.
- **Releases:** like everything else, it merges into `dev` and ships with the next release, so list it in that release's pull request and notes. An urgent fix to the released version goes into `main` instead (see [Branches](#branches-main-and-dev)).

To drop an idea, close its issue with **Close as not planned**.

## Checks on pull requests

Every pull request is checked automatically before it can merge. One person maintains this repo, so **no approving review is required**: GitHub doesn't let you approve your own pull request. The required checks are the gate.

| Check | Workflow | Runs on | Required on | What fails it |
|---|---|---|---|---|
| `build-and-test` | [CI](.github/workflows/ci.yml) | Pull requests into `dev` and `main` | `dev`, `main` | Any build warning (they count as errors), a failing test, or a NuGet package with a known vulnerability |
| `release-notes` | [Release notes](.github/workflows/release-notes.yml) | Pull requests into `main` | `main` | Missing or incomplete release notes (below) |
| `release-or-hotfix` | [Main branch guard](.github/workflows/guard-main.yml) | Pull requests into `main` | `main` | A pull request into `main` that isn't a release or a hotfix (see [Main branch guard](#main-branch-guard)) |

**CI** runs the same build and tests as `scripts/release.sh`, on GitHub's Ubuntu runners with the .NET 10 SDK:

```bash
dotnet build ResearchOutlineBuilder.slnx --configuration Release --nologo -warnaserror
dotnet test ResearchOutlineBuilder.slnx --configuration Release --no-build --nologo
dotnet list ResearchOutlineBuilder.slnx package --vulnerable --include-transitive
```

Run them locally to check before pushing. A new push to a pull request cancels its earlier run. To check a branch without a pull request: **Actions → CI → Run workflow**.

**Release notes:** a release or hotfix pull request into `main` adds its notes as `docs/release-notes/vX.Y.Z.md`, written from [the template](docs/release-notes/TEMPLATE.md). The check ([`.github/scripts/check-release-notes.sh`](.github/scripts/check-release-notes.sh)) fails if:

- there isn't exactly one notes file
- the version is already tagged, or isn't after the last release
- the version doesn't match a "Release vX.Y" title (which means vX.Y.0)
- the first line isn't `# vX.Y.Z: <name>`, followed by a one-sentence summary
- **What's new** (or **Fixed**) or the **Full list** links are missing
- a vX.Y.0 release has no **Not included yet**
- the release adds migrations and has no **Upgrading** section
- anything is left from the template

It runs again when the title is edited. To try it locally:

```bash
BASE_SHA=origin/main HEAD_SHA=HEAD PR_TITLE="Release v1.3" .github/scripts/check-release-notes.sh
```

### Rulesets

Set in the repo's **Settings → Rules → Rulesets**:

| Ruleset | Applies to | Rules | Bypass (repo admins) |
|---|---|---|---|
| **Protect main** | `main` (the default branch) | No deleting, no force pushes, changes only through a pull request (no approvals required, **merge commits only**), required checks: `build-and-test`, `release-notes`, `release-or-hotfix` | Only when merging a pull request, from its merge box (see [Main branch guard](#main-branch-guard)) |
| **Protect dev** | `dev` | No deleting, no force pushes, required check: `build-and-test` | Always. Direct pushes still work, such as merging `main` into `dev` after a hotfix. A pull request's merge box still waits for CI unless you tick the bypass option. |

### Dependabot

[`.github/dependabot.yml`](.github/dependabot.yml) opens pull requests **into `dev`** every Monday to update NuGet packages and the actions the workflows use. Minor and patch updates come together in one pull request for each kind; a major update comes on its own, since it can need code changes. CI checks each one like any other pull request. Merge them as they come, and look more closely at major updates. The app stays on .NET 10 (LTS), so Dependabot doesn't offer major updates to the packages that ship with .NET (`Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore*`, `Microsoft.Extensions.*`, `System.*`): those move to a new .NET version together, as one planned upgrade. Remove the `ignore` rule in `dependabot.yml` when you start it. **Dev branch issues** and **Set current sprint** skip Dependabot's pull requests, since those close no issues and don't get the `PROJECT_TOKEN` secret.

Actions in every workflow are pinned to a full commit SHA, with the version in a comment (`actions/checkout@<sha> # v7.0.1`), so a moved tag can't change what runs. Dependabot keeps the pins up to date.

## Project automation

The project's built-in workflows (project menu **⋯ → Workflows**) keep the board up to date:

| Workflow | What it does |
|---|---|
| Auto-add to project | Adds new open issues from this repo to the project (filter `is:issue is:open`). Pull requests aren't added, so each piece of work has one card. |
| Auto-add sub-issues to project | Adds an issue's sub-issues to the project when they're created |
| Item added to project | Sets Status to **Todo** |
| Pull request linked to issue | Sets Status to **In Review** when a pull request says "Closes #N" |
| Item closed | Sets Status to **Done** |
| Pull request merged | Sets Status to **Done** |

**Auto-close issue** is off: moving a card to Done doesn't close its issue. Issues close when their pull request merges, or by closing them directly. Moving an issue to **In Progress** is done by hand when its branch is created. Milestones are never set automatically. Sprints are set only by the action below, and only on issues that don't have one.

### Dev branch issues action

GitHub only links a pull request to the issues it closes ("Closes #N") when the pull request targets the default branch, `main`. Pull requests into `dev` don't get that, so an action ([`.github/workflows/dev-branch-issues.yml`](.github/workflows/dev-branch-issues.yml)) does it instead, reading "Closes #N" from the pull request's description:

| When | What it does |
|---|---|
| A pull request into `dev` opens, is edited, or is marked ready for review | While the pull request is open, it's linked to each **open** issue it closes, so it shows in the issue's **Development** section and the card's **Linked pull requests** (drafts too). Unless it's a draft, its open issues in **Todo** or **In Progress** move to **In Review** |
| It merges | Its open issues get a "Closed by #N" comment and are closed as completed; the **Item closed** workflow moves them to **Done** |
| It's closed without merging | Nothing changes |

### Main branch guard

`main` only takes a release or an urgent fix, so a check ([`.github/workflows/guard-main.yml`](.github/workflows/guard-main.yml)) runs on every pull request into `main`. It passes when the pull request comes from `dev` (a release) or has the `hotfix` label, and fails otherwise, with a message saying to change the base branch to `dev`. Adding or removing the label runs it again. It needs no secrets.

The check is **required**: a pull request into `main` can't be merged until it passes. It's part of the **Protect main** ruleset (repo **Settings → Rules → Rulesets**), which applies to the default branch, `main`:

| Rule | Effect |
|---|---|
| Restrict deletions | `main` can't be deleted |
| Block force pushes | `main`'s history can't be rewritten |
| Require a pull request before merging (0 approvals, merge commits only) | Every change reaches `main` through a pull request; no direct pushes. **Squash and rebase are turned off**, so a release keeps `dev`'s history and the next Release pull request shows only that release's changes |
| Require status checks: `release-or-hotfix`, `build-and-test`, `release-notes` | The Main branch guard, CI, and the release notes check must pass before merging (see [Checks on pull requests](#checks-on-pull-requests)) |

**Bypass:** repository admins (the repo's owner) can bypass the ruleset, but only when merging a pull request: the pull request's merge box shows an option to bypass the rules and merge. Use it only when the check itself is wrong or stuck, for example an urgent fix into `main` before the first release, since `main` doesn't have the check's workflow yet and the check never reports. It can't be used to push to `main` directly.

### Set current sprint action

The project's built-in workflows can't set the Sprint field, so a GitHub Action ([`.github/workflows/set-current-sprint.yml`](.github/workflows/set-current-sprint.yml)) does it. It gives an issue the current sprint when work on it starts and it has no Sprint yet. It never changes a Sprint that's already set, and never changes Status.

| When | What it does |
|---|---|
| Every 15 minutes | Cards in **In Progress** or **In Review** with no Sprint get the current sprint. Dragging a card to In Progress is enough; it can take up to 15 minutes, or longer when GitHub is busy. Schedules run from `main`, so a change to this one takes effect only when it's released. |
| A pull request opens, or its description is edited | The issues it closes ("Closes #N") get the current sprint right away, if they have none. |
| An issue is closed as completed | It gets the current sprint if it has none. Issues closed as not planned are left alone. |
| By hand | **Actions → Set current sprint → Run workflow** runs the same check as the 15-minute sweep. Tick **dry run** to only see what it would change. |

It's set up in the repo's **Settings → Secrets and variables → Actions**:

- **`CURRENT_SPRINT`** (variable): the current sprint's name, exactly as it appears in the Sprint field, for example `Sprint 1`. It's changed at each sprint planning by [Start next sprint](#start-next-sprint).
- **`PROJECT_TOKEN`** (secret): a classic personal access token with only the `project` scope. The workflow's built-in token can't edit a project owned by a personal account. If the token expires, the action's runs fail with a message saying so: create a new one and replace the secret.

### Start next sprint

Switches `CURRENT_SPRINT` to the next sprint at sprint planning, so the sprint doesn't have to be changed in Settings ([`.github/workflows/start-next-sprint.yml`](.github/workflows/start-next-sprint.yml)). Run it from **Actions → Start next sprint → Run workflow**:

- **Sprint to start:** leave it empty for the option after the current one, in the Sprint field's order, or type a sprint's name to switch to that one (for example to go back a sprint).
- **Dry run:** only reports what it would change.
- It stops, without changing anything, if the current sprint is the last option (add the next one to the Sprint field, with its goal, first) or if the typed name isn't a Sprint option.

It needs one more secret besides `PROJECT_TOKEN`: **`VARIABLES_TOKEN`**, a fine-grained personal access token for **this repository only**, with the repository permission **Variables: Read and write** and nothing else. The workflow's own token can't change variables, and adding the broad `repo` scope to `PROJECT_TOKEN` would give it far more access than it needs.

GitHub only shows **Run workflow** for workflows on the default branch, so the button appears once this workflow reaches `main` (at a release, or as a hotfix). Until then, change `CURRENT_SPRINT` in **Settings → Secrets and variables → Actions → Variables**.