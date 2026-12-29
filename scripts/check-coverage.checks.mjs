// Guards the coverage gate itself: the script must fail for the right reasons and
// pass only when every gated module clears its threshold.

import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';

import {
  GATED_MODULES,
  THRESHOLD_PERCENT,
  UI_THRESHOLD_PERCENT,
  evaluateCoverage,
  readPackages,
} from './check-coverage.mjs';

const scriptPath = fileURLToPath(new URL('./check-coverage.mjs', import.meta.url));

function cobertura(packages) {
  const body = packages
    .map(([name, rate]) => `<package name="${name}" line-rate="${rate}" branch-rate="0" />`)
    .join('');
  return `<?xml version="1.0" encoding="utf-8"?>\n<coverage line-rate="0.5"><packages>${body}</packages></coverage>\n`;
}

function makeRun(packages, options = {}) {
  const root = options.root ?? mkdtempSync(join(tmpdir(), 'cm-coverage-'));
  const run = join(root, options.folder ?? 'run-1');
  mkdirSync(run, { recursive: true });
  const report = join(run, 'coverage.cobertura.xml');
  writeFileSync(report, cobertura(packages));
  if (options.modified) utimesSync(report, options.modified, options.modified);
  return { root, report };
}

function runGate(root) {
  return spawnSync(process.execPath, [scriptPath, root], { encoding: 'utf8' });
}

function cleanup(t, root) {
  t.after(() => rmSync(root, { recursive: true, force: true }));
}

const good = [['CyberManager.Common', 0.895], ['CyberManager.Core', 0.68], ['CyberManager', 0.45]];

test('passes when every gated module clears the threshold', (t) => {
  const { root } = makeRun(good);
  cleanup(t, root);

  const result = runGate(root);

  assert.equal(result.status, 0, result.stderr);
  assert.match(result.stdout, /Coverage gate passed/);
});

test('passes exactly at the threshold and fails one tenth below it', (t) => {
  const atGate = makeRun([
    ['CyberManager.Common', THRESHOLD_PERCENT / 100],
    ['CyberManager.Core', THRESHOLD_PERCENT / 100],
    ['CyberManager', UI_THRESHOLD_PERCENT / 100],
  ]);
  const belowGate = makeRun([
    ['CyberManager.Common', 0.895],
    ['CyberManager.Core', (THRESHOLD_PERCENT - 0.1) / 100],
    ['CyberManager', 0.45],
  ]);
  cleanup(t, atGate.root);
  cleanup(t, belowGate.root);

  assert.equal(runGate(atGate.root).status, 0);
  const below = runGate(belowGate.root);
  assert.equal(below.status, 1);
  assert.match(below.stderr, new RegExp(`below the ${THRESHOLD_PERCENT}% gate`));
});

test('gates the WPF UI assembly at its own lower threshold', (t) => {
  const atGate = makeRun([
    ['CyberManager.Common', 0.895],
    ['CyberManager.Core', 0.68],
    ['CyberManager', UI_THRESHOLD_PERCENT / 100],
  ]);
  const belowGate = makeRun([
    ['CyberManager.Common', 0.895],
    ['CyberManager.Core', 0.68],
    ['CyberManager', (UI_THRESHOLD_PERCENT - 0.1) / 100],
  ]);
  cleanup(t, atGate.root);
  cleanup(t, belowGate.root);

  const passing = runGate(atGate.root);
  assert.equal(passing.status, 0, passing.stderr);
  assert.match(passing.stdout, /\| CyberManager\s+\|/);

  const below = runGate(belowGate.root);
  assert.equal(below.status, 1);
  assert.match(below.stderr, new RegExp(`CyberManager line coverage is .* below the ${UI_THRESHOLD_PERCENT}% gate`));
});

test('fails when a gated module is missing from the report', (t) => {
  const { root } = makeRun([['CyberManager.Common', 0.895]]);
  cleanup(t, root);

  const result = runGate(root);

  assert.equal(result.status, 1);
  assert.match(result.stderr, /CyberManager\.Core is missing/);
  assert.match(result.stderr, /CyberManager is missing/);
});

test('calls a 0% module next to measured data an instrumentation failure', (t) => {
  const { root } = makeRun([['CyberManager.Common', 0.895], ['CyberManager.Core', 0], ['CyberManager', 0.45]]);
  cleanup(t, root);

  const result = runGate(root);

  assert.equal(result.status, 1);
  assert.match(result.stderr, /instrumentation failure/);
});

test('fails when there is no report at all', (t) => {
  const root = mkdtempSync(join(tmpdir(), 'cm-coverage-empty-'));
  cleanup(t, root);

  const result = runGate(root);

  assert.equal(result.status, 1);
  assert.match(result.stderr, /No coverage report found/);
});

test('reads the newest run when several reports exist', (t) => {
  const root = mkdtempSync(join(tmpdir(), 'cm-coverage-multi-'));
  cleanup(t, root);
  const now = Date.now() / 1000;
  makeRun([['CyberManager.Common', 0.9], ['CyberManager.Core', 0.9], ['CyberManager', 0.45]], {
    root,
    folder: 'run-old',
    modified: new Date((now - 600) * 1000),
  });
  makeRun([['CyberManager.Common', 0.9], ['CyberManager.Core', 0.2], ['CyberManager', 0.45]], {
    root,
    folder: 'run-new',
    modified: new Date(now * 1000),
  });

  const result = runGate(root);

  assert.equal(result.status, 1, 'the newer report must win');
  assert.match(result.stdout, /run-new/);
});

test('reads package attributes in any order', (t) => {
  const root = mkdtempSync(join(tmpdir(), 'cm-coverage-order-'));
  cleanup(t, root);
  const report = join(root, 'coverage.cobertura.xml');
  writeFileSync(
    report,
    '<coverage><packages><package line-rate="0.71" name="CyberManager.Core" /></packages></coverage>',
  );

  const packages = readPackages(report);

  assert.equal(packages.get('CyberManager.Core'), 71);
});

test('evaluates every gated module without printing', () => {
  const result = evaluateCoverage(
    new Map([
      ['CyberManager.Common', 90],
      ['CyberManager.Core', 70],
      ['CyberManager', 45],
    ]),
  );

  assert.deepEqual(result.errors, []);
  assert.deepEqual(
    result.rows.map((row) => row.module),
    GATED_MODULES,
  );
});
