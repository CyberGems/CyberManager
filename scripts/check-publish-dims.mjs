import fs from 'node:fs'
import path from 'node:path'
import process from 'node:process'
import { fileURLToPath } from 'node:url'

/**
 * Publish-dims gate: scripts/captures.json, the screenshots log in
 * _Website and (optionally) freshly captured PNGs must agree on the published
 * dimensions. Weights are intentionally not gated: live metrics make them
 * drift on every capture, and verify-docs.mjs already checks the published
 * files against the logged weights.
 *
 * CyberManager has no Node toolchain, so PNG sizes are read straight from the
 * IHDR header instead of pulling in sharp.
 */

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const SLUG = 'cybermanager'
const MANIFEST = JSON.parse(fs.readFileSync(path.join(root, 'scripts', 'captures.json'), 'utf8'))
const DIMS = Object.fromEntries(
  Object.entries(MANIFEST.views).map(([view, spec]) => [view, { width: spec.width, height: spec.height }])
)
const LOG_URL = 'https://raw.githubusercontent.com/CyberGems/CyberGems.github.io/main/docs/screenshots-log.md'

function parseArgs(argv) {
  const opts = { generated: null }
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === '--generated' && argv[i + 1]) opts.generated = argv[++i]
  }
  return opts
}

/** Reads width and height from a PNG's IHDR chunk, or null for another format. */
function pngSize(file) {
  const header = fs.readFileSync(file).subarray(0, 24)
  const signature = '89504e470d0a1a0a'
  if (header.subarray(0, 8).toString('hex') !== signature) return null
  return { width: header.readUInt32BE(16), height: header.readUInt32BE(20) }
}

async function logRows() {
  const response = await fetch(LOG_URL)
  if (!response.ok) throw new Error(`cannot fetch the screenshots log: ${response.status}`)
  const text = await response.text()
  return text
    .split('\n')
    .filter((line) => !line.startsWith('>'))
    .filter((line) => line.includes(`public/screenshots/${SLUG}/`))
}

async function main() {
  const opts = parseArgs(process.argv.slice(2))
  const errors = []
  let checked = 0
  for (const line of await logRows()) {
    const match = line.match(new RegExp(`public/screenshots/${SLUG}/([a-z-]+)-(en|es)\\.webp`))
    if (!match) continue
    const [, view, lang] = match
    const dims = line.match(/\((\d+)x(\d+)\)/)
    if (!dims) {
      errors.push(`${SLUG} ${view} (${lang}): the log row has no (WxH) size`)
      continue
    }
    const logWidth = Number(dims[1])
    const logHeight = Number(dims[2])
    const constant = DIMS[view]
    if (constant && (constant.width !== logWidth || constant.height !== logHeight)) {
      errors.push(`${SLUG} ${view} (${lang}): scripts/capture-views.json publishes ${constant.width}x${constant.height} but the log records ${logWidth}x${logHeight}`)
    }
    if (opts.generated) {
      const file = path.join(opts.generated, `${view}-${lang}.png`)
      if (fs.existsSync(file)) {
        const size = pngSize(file)
        if (!size) {
          errors.push(`${SLUG} ${view} (${lang}): ${file} is not a PNG`)
        } else {
          // A screen at a scale factor captures at logSize x scale. The exact
          // factor depends on the machine, so require the same aspect and a
          // capture at least as large as the published size; the publish step
          // then downscales to the logged dimensions.
          const aspectDelta = Math.abs(size.width / size.height - logWidth / logHeight)
          if (aspectDelta > 0.01) {
            errors.push(`${SLUG} ${view} (${lang}): the generated PNG is ${size.width}x${size.height}, whose aspect does not match the logged ${logWidth}x${logHeight}`)
          } else if (size.width < logWidth || size.height < logHeight) {
            errors.push(`${SLUG} ${view} (${lang}): the generated PNG is ${size.width}x${size.height}, smaller than the logged ${logWidth}x${logHeight}`)
          }
        }
        checked += 1
      }
    } else if (constant) {
      checked += 1
    }
  }
  if (errors.length) {
    for (const error of errors) console.error(error)
    process.exitCode = 1
    return
  }
  console.log(`Shots publish dims gate ok for ${SLUG} (${checked} checks)`)
}

main().catch((error) => {
  console.error(error.message)
  process.exitCode = 1
})
