// Guards the release summary that becomes the GitHub release description: it must
// exist once, read like release notes and not repeat the app name or a version
// token. The validation is exported so its own tests can drive it with fixtures.

import { readFileSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { resolve } from 'node:path';

const DEFAULT_TEMPLATE = fileURLToPath(new URL('../release-template.md', import.meta.url));

const startMarker = '<!-- changelog-summary:start -->';
const endMarker = '<!-- changelog-summary:end -->';

export function validateReleaseSummary(template, version = '0.0.0') {
  const errors = [];

  const count = (value, token) => value.split(token).length - 1;
  if (count(template, startMarker) !== 1 || count(template, endMarker) !== 1) {
    errors.push('Release template must contain exactly one changelog summary marker pair.');
  }

  const start = template.indexOf(startMarker);
  const end = template.indexOf(endMarker);
  let summary = '';

  if (start >= 0 && end > start) {
    summary = template
      .slice(start + startMarker.length, end)
      .replace(/<!--\s*[\s\S]*?-->/g, ' ')
      .replace(/\[([^\]]+)\]\([^)]*\)/g, '$1')
      .replace(/[*_~`>#]/g, '')
      .replace(/\s+/g, ' ')
      .trim();
  }

  const words = summary.match(/[A-Za-z0-9][A-Za-z0-9'’-]*/g) ?? [];
  const appName = template.match(/^##\s+.*?\b(Cyber[A-Za-z0-9]+)\s+\{\{VERSION\}\}/m)?.[1];

  if (!summary) errors.push('Release summary is empty.');
  if (words.length < 20 || words.length > 55) {
    errors.push(`Release summary must contain 20-55 words; found ${words.length}.`);
  }
  if (summary.length > 360) errors.push('Release summary must be 360 characters or fewer.');
  if (/welcome\s+to\s+(?:the\s+)?official/i.test(summary)) {
    errors.push('Release summary must lead with changes, not a generic welcome.');
  }
  if (/\{\{(?:VERSION|RAW_VERSION|VERSION_NUM)\}\}/i.test(summary)) {
    errors.push('Release summary must not repeat a version token.');
  }
  if (/\b(?:TODO|TBD|REPLACE)\b/i.test(summary)) {
    errors.push('Release summary still contains placeholder text.');
  }
  if (appName && new RegExp(`\\b${appName}\\b`, 'i').test(summary)) {
    errors.push(`Release summary must not repeat the app name (${appName}).`);
  }

const highlightLines = template.split(/\r?\n/);
const highlightEmoji = /\p{Extended_Pictographic}|\p{Regional_Indicator}/u;
for (const [label, heading] of [
  ['English highlights', /^#{1,6}\s.*Highlights\s*$/i],
  ['Spanish highlights', /^#{1,6}\s.*Novedades destacadas\s*$/i],
]) {
  const index = highlightLines.findIndex(line => heading.test(line));
  if (index < 0) {
    errors.push(`${label} heading not found.`);
    continue;
  }
  let bullets = 0;
  for (const line of highlightLines.slice(index + 1)) {
    if (/^#{1,6}\s/.test(line) || /^<\/?details\b/i.test(line) || /^\s*---+\s*$/.test(line)) break;
    const bullet = line.match(/^\s*[-*+]\s+(.*)$/);
    if (!bullet) continue;
    bullets += 1;
    if (!highlightEmoji.test(bullet[1].slice(0, 8))) {
      errors.push(`${label} bullet ${bullets} must start with an emoji.`);
    }
  }
  if (!bullets) errors.push(`${label} has no bullets.`);
}

  // GitHub truncates release bodies around 10,000 characters in the releases list
  // preview and can cut a link or table in half. Keep the rendered body below it.
  const MAX_RENDERED_CHARS = 9700;
  const rendered = template
    .replace(/\{\{VERSION_NUM\}\}/g, version)
    .replace(/\{\{VERSION\}\}/g, `v${version}`)
    .replace(/\{\{INSTALLER_HASH\}\}/g, 'x'.repeat(64))
    .replace(/\{\{PORTABLE_HASH\}\}/g, 'x'.repeat(64))
    .replace(/<!--[\s\S]*?-->/g, '')
    .replace(/\r\n/g, '\n')
    .trim();
  if (rendered.length > MAX_RENDERED_CHARS) {
    errors.push(
      `Rendered release notes are ${rendered.length} characters; keep them at ${MAX_RENDERED_CHARS} or fewer so GitHub does not truncate the preview and break the footer.`,
    );
  }

  return { errors, words: words.length, summary, renderedLength: rendered.length, maxRenderedChars: MAX_RENDERED_CHARS };
}

function main(argv) {
  const path = argv[2] ? resolve(argv[2]) : DEFAULT_TEMPLATE;
  const template = readFileSync(path, 'utf8');
  const props = readFileSync(new URL('../../Directory.Build.props', import.meta.url), 'utf8');
  const version = props.match(/<Version>([^<]+)<\/Version>/)?.[1] ?? '0.0.0';
  const { errors, words, renderedLength, maxRenderedChars } = validateReleaseSummary(template, version);

  if (errors.length > 0) {
    for (const error of errors) console.error(`::error::${error}`);
    return 1;
  }

  console.log(`Release summary valid: ${words} words. Rendered notes ${renderedLength}/${maxRenderedChars} chars.`);
  return 0;
}

function invokedDirectly() {
  const entry = process.argv[1];
  if (!entry) return false;
  const normalize = (value) => (process.platform === 'win32' ? value.toLowerCase() : value);
  const self = fileURLToPath(import.meta.url);
  return normalize(pathToFileURL(resolve(entry)).href) === normalize(pathToFileURL(self).href);
}

if (invokedDirectly()) {
  process.exit(main(process.argv));
}
