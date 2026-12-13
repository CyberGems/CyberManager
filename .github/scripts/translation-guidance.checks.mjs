import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import test from 'node:test';

const workflow = readFileSync(new URL('../workflows/translation-pr.yml', import.meta.url), 'utf8');
const source = workflow.match(/          script: \|\r?\n([\s\S]*?)\r?\n  fork-guidance:/)?.[1];
assert.ok(source, 'The metadata-only guidance script must be present');
const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor;
const run = new AsyncFunction('github', 'context', source);
const marker = '<!-- cybergems-translation-guide -->';

async function simulate(files, comments = []) {
  const created = [], updated = [];
  const github = {
    rest: {
      pulls: { listFiles: 'files' },
      issues: {
        listComments: 'comments',
        createComment: async request => created.push(request),
        updateComment: async request => updated.push(request)
      }
    },
    paginate: async route => route === 'files' ? files.map(filename => ({ filename })) : comments
  };
  await run(github, { issue: { owner: 'CyberGems', repo: 'CyberManager', number: 68 } });
  return { created, updated };
}

test('Unrelated files do not generate a comment', async () => {
  assert.deepEqual(await simulate(['README.md', 'package.json']), { created: [], updated: [] });
});

test('Catalog changes create one bilingual comment on the intended PR', async () => {
  const { created, updated } = await simulate(['src/CyberManager.Common/I18n/Locales/es.json']);
  assert.equal(created.length, 1);
  assert.equal(updated.length, 0);
  assert.equal(created[0].issue_number, 68);
  assert.equal(created[0].owner, 'CyberGems');
  assert.equal(created[0].repo, 'CyberManager');
  assert.match(created[0].body, /Translation checklist \/ Lista de traducción/);
  assert.match(created[0].body, /check-i18n\.ps1/);
});

test('Reruns update the existing bot comment instead of duplicating it', async () => {
  const result = await simulate(['Locales/en.json'], [{ id: 17, user: { type: 'Bot' }, body: marker }]);
  assert.equal(result.created.length, 0);
  assert.equal(result.updated.length, 1);
  assert.equal(result.updated[0].comment_id, 17);
});

test('A human comment containing the marker is left untouched', async () => {
  const result = await simulate(['localization/de.json'], [{ id: 19, user: { type: 'User' }, body: marker }]);
  assert.equal(result.created.length, 1);
  assert.equal(result.updated.length, 0);
});

test('Guidance never checks out code and only its same-repository job can write PR comments', () => {
  assert.doesNotMatch(workflow, /uses:\s*actions\/checkout/);
  assert.doesNotMatch(workflow, /pull_request_target:/);
  const topPermissions = workflow.match(/^permissions:\r?\n([\s\S]*?)\r?\njobs:/m)?.[1];
  assert.doesNotMatch(topPermissions, /write/);
  assert.match(workflow, /if: github\.event\.pull_request\.head\.repo\.full_name == github\.repository/);
  assert.match(workflow, /if: github\.event\.pull_request\.head\.repo\.full_name != github\.repository/);
  assert.equal((workflow.match(/pull-requests: write/g) ?? []).length, 1);
});
