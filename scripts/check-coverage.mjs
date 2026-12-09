// Enforces the unit-test coverage gate from the Cobertura report the Coverlet
// collector writes. The gate is per module: every measured module must reach the
// threshold on its own, so one well covered module cannot mask a drop in another.
//
// It also distinguishes a real regression from a measurement that produced no
// hits at all, which is what the msbuild integration used to do at random: a
// module at 0% while another module reports data is an instrumentation failure,
// not a coverage result, and the message says so.

import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';

const THRESHOLD_PERCENT = 60;

// Modules under the gate. The WPF UI assembly is excluded on purpose: its
// behaviour is covered by UI validation, not by unit tests.
const GATED_MODULES = ['CyberManager.Common', 'CyberManager.Core'];

const defaultRoot = 'tests/CyberManager.Tests/TestResults/coverage';
const roots = process.argv.slice(2).length > 0 ? process.argv.slice(2) : [defaultRoot];

function findNewestReport(directory) {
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

function readPackages(reportPath) {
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

let report = null;
for (const root of roots) {
  const found = findNewestReport(resolve(root));
  if (found && (report === null || found.modified > report.modified)) report = found;
}

if (report === null) {
  console.error(`::error::No coverage report found under ${roots.join(', ')}.`);
  process.exit(1);
}

const packages = readPackages(report.path);
const errors = [];

console.log(`Coverage report: ${report.path}`);
console.log('');
console.log('| Module              | Line   | Gate   |');
console.log('| ------------------- | ------ | ------ |');

for (const module of GATED_MODULES) {
  const rate = packages.get(module);
  if (rate === undefined) {
    console.log(`| ${module.padEnd(19)} | missing | ${THRESHOLD_PERCENT}% |`);
    errors.push(`${module} is missing from the coverage report, so the gate cannot be measured.`);
    continue;
  }
  const status = rate >= THRESHOLD_PERCENT ? 'pass' : 'fail';
  console.log(`| ${module.padEnd(19)} | ${rate.toFixed(2)}% | ${THRESHOLD_PERCENT}% |`);
  if (rate < THRESHOLD_PERCENT) {
    errors.push(`${module} line coverage is ${rate.toFixed(2)}%, below the ${THRESHOLD_PERCENT}% gate.`);
  }
}

const others = [...packages.entries()].filter(([name]) => !GATED_MODULES.includes(name) && name !== 'CyberManager');
for (const [name, rate] of others) {
  console.log(`| ${name.padEnd(19)} | ${rate.toFixed(2)}% | not gated |`);
}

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

if (errors.length > 0) {
  for (const error of errors) console.error(`::error::${error}`);
  process.exit(1);
}

console.log('');
console.log(`Coverage gate passed: every gated module is at or above ${THRESHOLD_PERCENT}%.`);
