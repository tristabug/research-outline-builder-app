<!--
Release notes template. Copy this file to docs/release-notes/vX.Y.Z.md in the
Release vX.Y pull request (or the hotfix pull request), fill it in, and delete
these comments and any section marked (optional) that doesn't apply.

The release pipeline publishes the file as the GitHub Release. Its name comes
from the file's first line, so keep that line as "# vX.Y.Z: <name>".
CI checks the file's version and required headings on every pull request into main.

Rules:
- Write for people who use the app, not for developers: what they can do now
  that they couldn't before. Leave out refactors, tests, CI, and docs, unless a
  user would notice them.
- One bullet per change: a **bold name**, then what it does, then the issue
  numbers, e.g. (#35, #70). Every closed issue in the milestone that a user
  would notice appears in a bullet.
- Use the app's own words for pages and buttons (Log in, My Outlines, Resource
  Library), exactly as they appear in the app.
- Plain sentences. No "we're excited to", no emoji, no marketing.
- Full URLs in links (the Release page isn't in the repo, so relative links
  break).
- Nothing private: no resource names, IP addresses, emails, or user data.
-->

# vX.Y.Z: <Milestone name, e.g. "Accounts & Login"; for a patch, a short name for the fix>

<One sentence: what this version means for someone using the app.>

## What's new

- **<Feature name>:** <What someone can do now, in the app's words.> (#<issue>)
- **<Feature name>:** <...> (#<issue>, #<issue>)

## Fixed (optional)

- **<What was wrong>:** <what happens now instead>. (#<issue>)

## Upgrading a database from vX.Y (required if this release adds migrations or changes settings)

Apply the new migrations, `<MigrationName>` and `<MigrationName>`, before running vX.Y (`dotnet ef database update`). <Anything else to do once, such as a new setting.> See [Running Locally](https://github.com/tristabug/research-outline-builder-app#running-locally) and [DEPLOYMENT.md](https://github.com/tristabug/research-outline-builder-app/blob/main/docs/DEPLOYMENT.md).

## Not included yet

<Known gaps someone might look for, and what's planned next.> See the [milestones](https://github.com/tristabug/research-outline-builder-app/milestones) for what comes next.

**Full list:** [vX.Y milestone](https://github.com/tristabug/research-outline-builder-app/milestone/<n>?closed=1) · [Release vX.Y pull request (#<n>)](https://github.com/tristabug/research-outline-builder-app/pull/<n>) · [Changes since v<previous>](https://github.com/tristabug/research-outline-builder-app/compare/v<previous>...vX.Y.Z)
