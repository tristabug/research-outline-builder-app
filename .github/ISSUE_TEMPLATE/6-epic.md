---
name: Epic (one per version)
about: "The working record for a version: its goal, design, plan, and decisions."
title: "Epic: "
labels: [epic]
assignees: tristabug
---

<!--
One epic per version, in that version's milestone. Before the version is planned,
fill in Goal, Scope, and the size estimate only. At release planning, add the version's
issues as sub-issues and fill in the rest. Keep it open, and update it as decisions are
made, until every sub-issue is closed, merged, and tested and the Release is published.
Never write sprints here.
-->
**Epic** for vX.Y. Not planned yet: this will be broken into issues when vX.Y is planned.

## Goal
What the version delivers, in a sentence or two.

## Scope
- What's included

Estimated size: about N sprints.

## Design
How the version works and why, including options considered and turned down. (Filled in at planning.)

## Plan

| Order | Issue | Depends on |
|---|---|---|
| 1 | #N | |

Each issue has a **Docs** task for the documentation it changes.

## Decisions log
Newest last. Add an entry whenever a decision is made or changed.

- **YYYY-MM-DD** · Decision

## Open questions
- None yet.

## Done when
- Every sub-issue is closed, its pull request merged, and its "Done when" checks pass
- vX.Y is deployed and tested on the hosted app
- The vX.Y Release is published and the milestone is closed
