// Guards the release summary guard: the summary that ships as the GitHub release
// description must be rejected for every reason the workflow depends on.

import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';

import { validateReleaseSummary } from './validate-release-summary.mjs';

const scriptPath = fileURLToPath(new URL('./validate-release-summary.mjs', import.meta.url));
const shippedTemplate = fileURLToPath(new URL('../release-template.md', import.meta.url));

const START = '<!-- changelog-summary:start -->';
const END = '<!-- changelog-summary:end -->';

function words(count, prefix = 'word') {
  return Array.from({ length: count }, (_, index) => `${prefix}${index}`).join(' ');
}

function template(summary, options = {}) {
  const heading = options.heading ?? '## ⚡ CyberManager {{VERSION}}: Release Notes';
  const startCount = options.startCount ?? 1;
  const endCount = options.endCount ?? 1;
  const emoji = options.emoji ?? '🎨';
  const bullet = `${emoji ? `${emoji} ` : ''}**Highlight**: ${words(8)}`;
  return [
    heading, '',
    START.repeat(startCount), summary, END.repeat(endCount), '',
    '### ✨ Key Features & Highlights', '',
    `- ${bullet}`, '',
    '<details>', '<summary>🇪🇸 Ver notas de la versión en Español</summary>', '',
    '### ✨ Novedades destacadas', '',
    `- ${bullet}`, '',
    '</details>', '',
  ].join('\n');
}

function runCli(path) {
  return spawnSync(process.execPath, path ? [scriptPath, path] : [scriptPath], { encoding: 'utf8' });
}

function writeFixture(t, contents) {
  const root = mkdtempSync(join(tmpdir(), 'cm-summary-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  const path = join(root, 'release-template.md');
  writeFileSync(path, contents);
  return path;
}

test('accepts a well formed summary', () => {
  const result = validateReleaseSummary(template(words(30)));

  assert.deepEqual(result.errors, []);
  assert.equal(result.words, 30);
});

test('accepts the template that ships in the repository', () => {
  const result = validateReleaseSummary(readFileSync(shippedTemplate, 'utf8'));

  assert.deepEqual(result.errors, []);
});

test('accepts the shortest and the longest allowed summary', () => {
  assert.deepEqual(validateReleaseSummary(template(words(20))).errors, []);
  assert.deepEqual(validateReleaseSummary(template(words(55, 'a'))).errors, []);
});

test('requires exactly one marker pair', () => {
  const missing = validateReleaseSummary(template(words(30), { startCount: 0 }));
  const duplicated = validateReleaseSummary(template(words(30), { startCount: 2 }));

  assert.ok(missing.errors.some((error) => error.includes('exactly one changelog summary marker pair')));
  assert.ok(missing.errors.includes('Release summary is empty.'));
  assert.ok(duplicated.errors.some((error) => error.includes('exactly one changelog summary marker pair')));
});

test('rejects an empty summary', () => {
  const result = validateReleaseSummary(template(''));

  assert.ok(result.errors.includes('Release summary is empty.'));
});

test('rejects a summary outside the 20-55 word window', () => {
  const short = validateReleaseSummary(template(words(19)));
  const long = validateReleaseSummary(template(words(56)));

  assert.ok(short.errors.some((error) => error.includes('found 19')));
  assert.ok(long.errors.some((error) => error.includes('found 56')));
});

test('rejects a summary longer than 360 characters', () => {
  const result = validateReleaseSummary(template(words(55, 'abcdefg')));

  assert.ok(result.errors.some((error) => error.includes('360 characters')));
});

test('rejects a generic welcome', () => {
  const summary = `Welcome to the official release, ${words(28)}`;
  const result = validateReleaseSummary(template(summary));

  assert.ok(result.errors.some((error) => error.includes('generic welcome')));
});

test('rejects a version token inside the summary', () => {
  const summary = `${words(28)} {{VERSION}}`;
  const result = validateReleaseSummary(template(summary));

  assert.ok(result.errors.some((error) => error.includes('version token')));
});

test('rejects placeholder text', () => {
  const summary = `${words(28)} TODO`;
  const result = validateReleaseSummary(template(summary));

  assert.ok(result.errors.some((error) => error.includes('placeholder text')));
});

test('rejects a summary that repeats the app name', () => {
  const summary = `CyberManager now ${words(28)}`;
  const result = validateReleaseSummary(template(summary));

  assert.ok(result.errors.some((error) => error.includes('repeat the app name (CyberManager)')));
});

test('rejects highlight bullets without an emoji', () => {
  const result = validateReleaseSummary(template(words(30), { emoji: '' }));

  assert.ok(result.errors.some((error) => error.includes('must start with an emoji')));
});

test('prints the word count for a valid template', (t) => {
  const path = writeFixture(t, template(words(30)));

  const result = runCli(path);

  assert.equal(result.status, 0, result.stderr);
  assert.match(result.stdout, /Release summary valid: 30 words\./);
});

test('fails with a workflow error annotation for an invalid template', (t) => {
  const path = writeFixture(t, template(words(5)));

  const result = runCli(path);

  assert.equal(result.status, 1);
  assert.match(result.stderr, /::error::Release summary must contain 20-55 words/);
});

test('validates the shipped template when no path is given', () => {
  const result = runCli();

  assert.equal(result.status, 0, result.stderr);
  assert.match(result.stdout, /Release summary valid: \d+ words\./);
});
