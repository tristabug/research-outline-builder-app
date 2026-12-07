// Board updates for pull requests into a branch other than the default branch
// (dev, where finished work waits for a release). GitHub only links a pull request to the issues it
// closes ("Closes #N") when it targets the default branch, so its built-in steps
// don't happen for these. Run by .github/workflows/dev-branch-issues.yml through
// actions/github-script, which passes in github, context, and core.
//
//   linkToIssues  pull request opened or edited (drafts too): it's linked to each issue
//                 it closes, so it shows in the issue's Development section and on its
//                 board card, the same as linking it by hand
//   markInReview  pull request opened or edited (not a draft): its open issues
//                 move to In Review, if they're in Todo or In Progress
//   closeIssues   pull request merged: its open issues are closed as completed,
//                 and the project's "Item closed" workflow moves them to Done

const { closingRefs } = require('./set-current-sprint.js');

const MOVE_TO_REVIEW_FROM = ['Todo', 'In Progress'];

// needs a token that can edit the project (PROJECT_TOKEN)
async function markInReview({ github, context, core }) {
  const pr = context.payload.pull_request;
  if (pr.draft) {
    core.info(`#${pr.number} is a draft: issues stay where they are.`);
    return;
  }
  const numbers = closingRefs(pr.body);
  if (numbers.length === 0) {
    core.info(`#${pr.number} doesn't say "Closes #N": nothing to move.`);
    return;
  }
  const owner = process.env.PROJECT_OWNER;
  const number = Number(process.env.PROJECT_NUMBER);
  const dryRun = process.env.DRY_RUN === 'true';

  const { user } = await github.graphql(
    `query($owner: String!, $number: Int!) {
      user(login: $owner) {
        projectV2(number: $number) {
          id
          field(name: "Status") { ... on ProjectV2SingleSelectField { id options { id name } } }
        }
      }
    }`,
    { owner, number }
  );
  const project = user.projectV2;
  const inReview = project.field.options.find(o => o.name === 'In Review');

  for (const issueNumber of numbers) {
    const { repository } = await github.graphql(
      `query($owner: String!, $repo: String!, $number: Int!) {
        repository(owner: $owner, name: $repo) {
          issue(number: $number) {
            state
            projectItems(first: 20) {
              nodes {
                id project { id }
                status: fieldValueByName(name: "Status") {
                  ... on ProjectV2ItemFieldSingleSelectValue { name }
                }
              }
            }
          }
        }
      }`,
      { owner: context.repo.owner, repo: context.repo.repo, number: issueNumber }
    );
    const issue = repository.issue;
    const card = issue?.projectItems.nodes.find(i => i.project.id === project.id);
    if (!issue || issue.state !== 'OPEN' || !card) {
      core.info(`#${issueNumber} isn't an open issue on the project: skipped.`);
      continue;
    }
    const status = card.status?.name;
    if (!MOVE_TO_REVIEW_FROM.includes(status)) {
      core.info(`#${issueNumber} is in ${status || 'no status'}: left as is.`);
      continue;
    }
    if (dryRun) {
      core.info(`[dry run] would move #${issueNumber} from ${status} to In Review`);
      continue;
    }
    await github.graphql(
      `mutation($project: ID!, $item: ID!, $field: ID!, $option: String!) {
        updateProjectV2ItemFieldValue(input: {
          projectId: $project, itemId: $item, fieldId: $field,
          value: { singleSelectOptionId: $option }
        }) { clientMutationId }
      }`,
      { project: project.id, item: card.id, field: project.field.id, option: inReview.id }
    );
    core.info(`Moved #${issueNumber} from ${status} to In Review.`);
  }
}

// needs a token that can edit issues (the workflow's GITHUB_TOKEN)
async function linkToIssues({ github, context, core }) {
  const pr = context.payload.pull_request;
  // Linking moves the issue to In Review (the project's built-in "Pull request linked to
  // issue" workflow), even when the issue is already closed. So only link while the pull
  // request is open, and only to open issues: editing a merged pull request's description
  // must not pull its closed issues back out of Done.
  if (pr.state !== 'open') {
    core.info(`#${pr.number} is ${pr.merged ? 'merged' : 'closed'}: nothing is linked.`);
    return;
  }
  const numbers = closingRefs(pr.body);
  if (numbers.length === 0) {
    core.info(`#${pr.number} doesn't say "Closes #N": nothing to link.`);
    return;
  }
  const dryRun = process.env.DRY_RUN === 'true';
  for (const issueNumber of numbers) {
    let issue = null;
    try {
      const { repository } = await github.graphql(
        `query($owner: String!, $repo: String!, $number: Int!) {
          repository(owner: $owner, name: $repo) {
            issue(number: $number) {
              id
              state
              closedByPullRequestsReferences(first: 25, includeClosedPrs: true) { nodes { number } }
            }
          }
        }`,
        { owner: context.repo.owner, repo: context.repo.repo, number: issueNumber }
      );
      issue = repository.issue;
    } catch (error) {
      // GitHub answers "not found" with an error, for example when #N is a pull request
      core.info(`Couldn't read #${issueNumber} as an issue (${error.message.slice(0, 120)}).`);
    }
    if (!issue) {
      core.info(`#${issueNumber} isn't an issue: skipped.`);
      continue;
    }
    if (issue.closedByPullRequestsReferences.nodes.some(p => p.number === pr.number)) {
      core.info(`#${pr.number} is already linked to #${issueNumber}.`);
      continue;
    }
    if (issue.state !== 'OPEN') {
      core.info(`#${issueNumber} is closed: not linked, so it stays in Done.`);
      continue;
    }
    if (dryRun) {
      core.info(`[dry run] would link #${pr.number} to #${issueNumber}`);
      continue;
    }
    // the same link as Development -> Link a pull request on the issue
    await github.graphql(
      `mutation($issue: ID!, $pr: ID!) {
        addCloseIssueReferences(input: { issueId: $issue, pullRequestIds: [$pr] }) { clientMutationId }
      }`,
      { issue: issue.id, pr: pr.node_id }
    );
    core.info(`Linked #${pr.number} to #${issueNumber}.`);
  }
}

// needs a token that can close issues (the workflow's GITHUB_TOKEN)
async function closeIssues({ github, context, core }) {
  const pr = context.payload.pull_request;
  if (!pr.merged) {
    core.info(`#${pr.number} was closed without merging: issues stay open.`);
    return;
  }
  const numbers = closingRefs(pr.body);
  if (numbers.length === 0) {
    core.info(`#${pr.number} doesn't say "Closes #N": nothing to close.`);
    return;
  }
  const dryRun = process.env.DRY_RUN === 'true';
  for (const issueNumber of numbers) {
    const { data: issue } = await github.rest.issues.get({ ...context.repo, issue_number: issueNumber });
    if (issue.pull_request || issue.state !== 'open') {
      core.info(`#${issueNumber} isn't an open issue: skipped.`);
      continue;
    }
    if (dryRun) {
      core.info(`[dry run] would close #${issueNumber}`);
      continue;
    }
    await github.rest.issues.createComment({
      ...context.repo, issue_number: issueNumber,
      body: `Closed by #${pr.number}, merged into \`${pr.base.ref}\`.`,
    });
    await github.rest.issues.update({
      ...context.repo, issue_number: issueNumber, state: 'closed', state_reason: 'completed',
    });
    core.info(`Closed #${issueNumber}.`);
  }
}

module.exports = { linkToIssues, markInReview, closeIssues };
