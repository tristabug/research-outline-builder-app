// Sets the project's Sprint field to the current sprint on issues that are being
// worked on but have no Sprint yet. Run by .github/workflows/set-current-sprint.yml
// through actions/github-script, which passes in github, context, and core.
//
// It never changes a Sprint that's already set, and never touches Status.
//
// Settings (environment variables):
//   CURRENT_SPRINT  name of the current Sprint option, e.g. "Sprint 1" (repo variable)
//   PROJECT_OWNER   user that owns the project, e.g. "tristabug"
//   PROJECT_NUMBER  the project's number, e.g. 6
//   DRY_RUN         "true" to only report what would change

const ACTIVE_STATUSES = ['In Progress', 'In Review'];

const main = async ({ github, context, core }) => {
  const sprintName = (process.env.CURRENT_SPRINT || '').trim();
  const owner = process.env.PROJECT_OWNER;
  const number = Number(process.env.PROJECT_NUMBER);
  const dryRun = process.env.DRY_RUN === 'true';
  const repo = `${context.repo.owner}/${context.repo.repo}`;

  if (!sprintName) {
    core.setFailed('The CURRENT_SPRINT repo variable is empty. Set it to the current sprint, e.g. "Sprint 1".');
    return;
  }

  // the project, its Sprint field, and the option for the current sprint
  const { user } = await github.graphql(
    `query($owner: String!, $number: Int!) {
      user(login: $owner) {
        projectV2(number: $number) {
          id
          field(name: "Sprint") {
            ... on ProjectV2SingleSelectField { id options { id name } }
          }
        }
      }
    }`,
    { owner, number }
  );
  const project = user?.projectV2;
  if (!project?.field) {
    core.setFailed(`Couldn't find project ${owner}/${number} or its Sprint field. Check that PROJECT_TOKEN has the "project" scope.`);
    return;
  }
  const option = project.field.options.find(o => o.name === sprintName);
  if (!option) {
    const names = project.field.options.map(o => `"${o.name}"`).join(', ');
    core.setFailed(`CURRENT_SPRINT is "${sprintName}", but the Sprint field only has ${names}.`);
    return;
  }

  // collect the project items (cards) to update, depending on what ran this
  const event = context.eventName;
  let targets = [];
  if (event === 'pull_request') {
    targets = await itemsForPullRequest(github, context, project.id);
  } else if (event === 'issues') {
    if (context.payload.issue.state_reason === 'not_planned') {
      core.info(`#${context.payload.issue.number} was closed as not planned: no sprint needed.`);
      return;
    }
    targets = await itemsForIssue(github, context, project.id);
  } else {
    // schedule or workflow_dispatch: sweep the board
    targets = await activeItemsWithoutSprint(github, owner, number, repo);
  }

  const toSet = targets.filter(t => !t.sprint);
  for (const t of targets.filter(t => t.sprint)) {
    core.info(`#${t.number} already has ${t.sprint}: left as is.`);
  }
  if (toSet.length === 0) {
    core.info('Nothing to update.');
    return;
  }

  for (const t of toSet) {
    if (dryRun) {
      core.info(`[dry run] would set #${t.number} to ${sprintName}`);
      continue;
    }
    await github.graphql(
      `mutation($project: ID!, $item: ID!, $field: ID!, $option: String!) {
        updateProjectV2ItemFieldValue(input: {
          projectId: $project, itemId: $item, fieldId: $field,
          value: { singleSelectOptionId: $option }
        }) { clientMutationId }
      }`,
      { project: project.id, item: t.itemId, field: project.field.id, option: option.id }
    );
    core.info(`Set #${t.number} to ${sprintName}.`);
  }
  await core.summary
    .addRaw(`${dryRun ? 'Would set' : 'Set'} ${toSet.length} issue(s) to ${sprintName}: `)
    .addRaw(toSet.map(t => `#${t.number}`).join(', '))
    .write();
};

// the Sprint value fragment shared by every query
const SPRINT_FIELD = `sprint: fieldValueByName(name: "Sprint") {
  ... on ProjectV2ItemFieldSingleSelectValue { name }
}`;

// cards for this repo's issues in In Progress or In Review
async function activeItemsWithoutSprint(github, owner, number, repo) {
  const found = [];
  let after = null;
  do {
    const { user } = await github.graphql(
      `query($owner: String!, $number: Int!, $after: String) {
        user(login: $owner) {
          projectV2(number: $number) {
            items(first: 100, after: $after) {
              pageInfo { hasNextPage endCursor }
              nodes {
                id
                status: fieldValueByName(name: "Status") {
                  ... on ProjectV2ItemFieldSingleSelectValue { name }
                }
                ${SPRINT_FIELD}
                content { ... on Issue { number repository { nameWithOwner } } }
              }
            }
          }
        }
      }`,
      { owner, number, after }
    );
    const page = user.projectV2.items;
    for (const item of page.nodes) {
      const issue = item.content;
      if (!issue?.number || issue.repository.nameWithOwner !== repo) continue;
      if (!ACTIVE_STATUSES.includes(item.status?.name)) continue;
      found.push({ itemId: item.id, number: issue.number, sprint: item.sprint?.name });
    }
    after = page.pageInfo.hasNextPage ? page.pageInfo.endCursor : null;
  } while (after);
  return found;
}

// cards for the issues a pull request closes ("Closes #N"). GitHub only links
// pull requests into the default branch, so the description is read as well,
// for pull requests into other branches (such as dev).
async function itemsForPullRequest(github, context, projectId) {
  const pr = context.payload.pull_request;
  const { repository } = await github.graphql(
    `query($owner: String!, $repo: String!, $number: Int!) {
      repository(owner: $owner, name: $repo) {
        pullRequest(number: $number) { closingIssuesReferences(first: 20) { nodes { number } } }
      }
    }`,
    { owner: context.repo.owner, repo: context.repo.repo, number: pr.number }
  );
  const numbers = new Set([
    ...repository.pullRequest.closingIssuesReferences.nodes.map(i => i.number),
    ...closingRefs(pr.body),
  ]);
  const items = [];
  for (const number of numbers) {
    items.push(...await itemsForIssue(github, context, projectId, number));
  }
  return items;
}

// issue numbers after a closing keyword in a description: "Closes #12", "fixes #3"
function closingRefs(body) {
  const pattern = /\b(?:close[sd]?|fix(?:e[sd])?|resolve[sd]?)\s*:?\s+#(\d+)\b/gi;
  return [...(body || '').matchAll(pattern)].map(m => Number(m[1]));
}

// the card for one issue
async function itemsForIssue(github, context, projectId, number = context.payload.issue.number) {
  const { repository } = await github.graphql(
    `query($owner: String!, $repo: String!, $number: Int!) {
      repository(owner: $owner, name: $repo) {
        issue(number: $number) {
          number projectItems(first: 20) { nodes { id project { id } ${SPRINT_FIELD} } }
        }
      }
    }`,
    { owner: context.repo.owner, repo: context.repo.repo, number }
  );
  return repository.issue ? cardsInProject(repository.issue, projectId) : [];
}

function cardsInProject(issue, projectId) {
  return issue.projectItems.nodes
    .filter(item => item.project.id === projectId)
    .map(item => ({ itemId: item.id, number: issue.number, sprint: item.sprint?.name }));
}

module.exports = main;
module.exports.closingRefs = closingRefs;
