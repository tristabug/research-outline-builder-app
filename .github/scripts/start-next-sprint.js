// Works out which sprint "Start next sprint" should switch CURRENT_SPRINT to. Run by
// .github/workflows/start-next-sprint.yml through actions/github-script, which passes
// in github and core. It only decides and reports; the workflow's next step saves it.
//
// Settings (environment variables):
//   CURRENT_SPRINT   the sprint now (the repo variable)
//   REQUESTED        a sprint to switch to instead of the next one (optional)
//   PROJECT_OWNER    user that owns the project, e.g. "tristabug"
//   PROJECT_NUMBER   the project's number, e.g. 6

// The sprint to switch to: the requested one, or the option after the current one in
// the Sprint field's order. Returns { sprint } or { error }.
function pickNextSprint(options, current, requested) {
  if (requested) {
    return options.includes(requested)
      ? { sprint: requested }
      : { error: `"${requested}" isn't a Sprint option. The options are ${list(options)}.` };
  }
  const index = options.indexOf(current);
  if (index === -1) {
    return { error: `CURRENT_SPRINT is "${current || '(empty)'}", which isn't a Sprint option (${list(options)}). Run again and type the sprint to start.` };
  }
  if (index === options.length - 1) {
    return { error: `${current} is the last Sprint option. Add the next one (for example "${following(current)}") to the project's Sprint field, with its goal, then run this again.` };
  }
  return { sprint: options[index + 1] };
}

const list = options => options.map(o => `"${o}"`).join(', ');
// "Sprint 2" -> "Sprint 3", for the message above
const following = name => name.replace(/(\d+)$/, n => String(Number(n) + 1));

async function main({ github, core }) {
  const { user } = await github.graphql(
    `query($owner: String!, $number: Int!) {
      user(login: $owner) {
        projectV2(number: $number) {
          field(name: "Sprint") { ... on ProjectV2SingleSelectField { options { name } } }
        }
      }
    }`,
    { owner: process.env.PROJECT_OWNER, number: Number(process.env.PROJECT_NUMBER) }
  );
  const options = user?.projectV2?.field?.options?.map(o => o.name);
  if (!options?.length) {
    core.setFailed('Couldn\'t read the project\'s Sprint field. Check that PROJECT_TOKEN has the "project" scope.');
    return;
  }

  const current = (process.env.CURRENT_SPRINT || '').trim();
  const requested = (process.env.REQUESTED || '').trim();
  const { sprint, error } = pickNextSprint(options, current, requested);
  if (error) {
    core.setFailed(error);
    return;
  }
  if (sprint === current) {
    core.info(`CURRENT_SPRINT is already ${sprint}: nothing to change.`);
  } else {
    core.info(`CURRENT_SPRINT: ${current || '(empty)'} -> ${sprint}`);
  }
  core.setOutput('sprint', sprint);
  core.setOutput('changed', String(sprint !== current));
}

module.exports = main;
module.exports.pickNextSprint = pickNextSprint;
