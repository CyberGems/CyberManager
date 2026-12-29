// Enforces the unit-test coverage gate from the Cobertura report the Coverlet
// collector writes. The gate is per module: every measured module must reach the
// threshold on its own, so one well covered module cannot mask a drop in another.
//
// It also distinguishes a real regression from a measurement that produced no
// hits at all: a module at 0% while another module reports data is an
// instrumentation failure, not a coverage result, and the message says so.

import { readFileSync, readdirSync, statSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { join, resolve } from 'node:path';

// Measured after moving to the collector: Common 89.5%, Core 67.6%. The gate
// keeps a couple of points of margin; raise it again as Core gains tests.
export const THRESHOLD_PERCENT = 65;

// The WPF UI assembly is measured too, with a lower gate: a large part of its
// behaviour depends on rendered windows and is covered by UI validation and the
// desktop E2E run, while its pure view-model and helper code is unit tested.
export const UI_THRESHOLD_PERCENT = 35;

// Modules under the gate, each with its own threshold.
export const GATED_THRESHOLDS = Object.freeze({
  'CyberManager.Common': THRESHOLD_PERCENT,
  'CyberManager.Core': THRESHOLD_PERCENT,
  'CyberManager': UI_THRESHOLD_PERCENT,
});

export const GATED_MODULES = Object.keys(GATED_THRESHOLDS);

const DEFAULT_ROOT = 'tests/CyberManager.Tests/TestResults/coverage';

export function findNewestReport(directory) {
  let newest = null;
  let entries;
  try {
    entries = readdirSync(directory, { withFileTypes: true });
  } catch {
    return null;
  }
  for (const entry of entries) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) {
      const found = findNewestReport(path);
      if (found && (newest === null || found.modified > newest.modified)) newest = found;
      continue;
    }
    if (entry.name !== 'coverage.cobertura.xml') continue;
    const modified = statSync(path).mtimeMs;
    if (newest === null || modified > newest.modified) newest = { path, modified };
  }
  return newest;
}

export function readPackages(reportPath) {
  const xml = readFileSync(reportPath, 'utf8');
  const packages = new Map();
  for (const match of xml.matchAll(/<package\b[^>]*>/g)) {
    const tag = match[0];
    const name = tag.match(/\bname="([^"]+)"/)?.[1];
    const rate = tag.match(/\bline-rate="([\d.]+)"/)?.[1];
    if (!name || rate === undefined) continue;
    packages.set(name, Number.parseFloat(rate) * 100);
  }
  return packages;
}

export function evaluateCoverage(packages) {
  const rows = [];
  const errors = [];

  for (const module of GATED_MODULES) {
    const threshold = GATED_THRESHOLDS[module];
    const rate = packages.get(module);
    if (rate === undefined) {
      rows.push({ module, rate: null, gated: true, threshold });
      errors.push(`${module} is missing from the coverage report, so the gate cannot be measured.`);
      continue;
    }
    rows.push({ module, rate, gated: true, threshold });
    if (rate < threshold) {
      errors.push(`${module} line coverage is ${rate.toFixed(2)}%, below the ${threshold}% gate.`);
    }
  }

  const others = [...packages.entries()]
    .filter(([name]) => !GATED_MODULES.includes(name))
    .map(([module, rate]) => ({ module, rate, gated: false }));

  // A gated module with no hits while the run produced data elsewhere means the
  // measurement failed, not that the module lost its tests.
  const measured = [...packages.values()].some((rate) => rate > 0);
  if (measured) {
    for (const module of GATED_MODULES) {
      if (packages.get(module) === 0) {
        errors.push(
          `${module} reported 0% while the run collected data for another module. ` +
          'That is an instrumentation failure, not a coverage regression: rerun the job before changing code.',
        );
      }
    }
  }

  return { rows, others, errors };
}

function printReport(reportPath, result) {
  console.log(`Coverage report: ${reportPath}`);
  console.log('');
  console.log('| Module              | Line    | Gate   |');
  console.log('| ------------------- | ------- | ------ |');
  for (const row of [...result.rows, ...result.others]) {
    const rate = row.rate === null ? 'missing' : `${row.rate.toFixed(2)}%`;
    const gate = row.gated ? `${row.threshold}%` : 'not gated';
    console.log(`| ${row.module.padEnd(19)} | ${rate.padEnd(7)} | ${gate.padEnd(6)} |`);
  }
  console.log('');
}

export function run(roots) {
  let report = null;
  for (const root of roots) {
    const found = findNewestReport(resolve(root));
    if (found && (report === null || found.modified > report.modified)) report = found;
  }

  if (report === null) {
    console.error(`::error::No coverage report found under ${roots.join(', ')}.`);
    return 1;
  }

  const result = evaluateCoverage(readPackages(report.path));
  printReport(report.path, result);

  if (result.errors.length > 0) {
    for (const error of result.errors) console.error(`::error::${error}`);
    return 1;
  }

  console.log('Coverage gate passed: every gated module is at or above its threshold.');
  return 0;
}

function invokedDirectly() {
  const entry = process.argv[1];
  if (!entry) return false;
  const self = fileURLToPath(import.meta.url);
  const normalize = (value) => (process.platform === 'win32' ? value.toLowerCase() : value);
  return normalize(pathToFileURL(resolve(entry)).href) === normalize(pathToFileURL(self).href);
}

if (invokedDirectly()) {
  const roots = process.argv.slice(2).length > 0 ? process.argv.slice(2) : [DEFAULT_ROOT];
  process.exit(run(roots));
}
