// Formats and validates the translation files in Translations/ (repo root).
//   node scripts/translations.ts --write   sorts and formats every file, then validates
//   node scripts/translations.ts --check   fails when a file is not formatted or breaks a rule
// Layout, rules and format: vite/translations-core.ts and .github/skills/i18n/SKILL.md.
import { writeFileSync } from 'node:fs'
import { relative } from 'node:path'
import {
  clientTranslationsDir,
  formatTranslationFile,
  isFormatted,
  readTranslationSet,
  serverTranslationsDir,
  translationsRoot,
  validateTranslationSet,
  type TranslationSet,
} from '../vite/translations-core.ts'

const write = process.argv.includes('--write')
const check = process.argv.includes('--check')
if (write === check) {
  process.stderr.write('Usage: node scripts/translations.ts --write | --check\n')
  process.exit(2)
}

const errors: string[] = []
const read = (dir: string): TranslationSet | undefined => {
  try {
    return readTranslationSet(dir)
  } catch (error) {
    errors.push((error as Error).message)
    return undefined
  }
}

const client = read(clientTranslationsDir)
const server = read(serverTranslationsDir)
const sets = [client, server].filter((s): s is TranslationSet => s !== undefined)
const name = (path: string) => relative(translationsRoot, path).replace(/\\/g, '/')

let formatted = 0
for (const set of sets) {
  const prefix = name(set.dir) ? `${name(set.dir)}/` : ''
  errors.push(...validateTranslationSet(set).map((e) => `${prefix}${e}`))
  for (const file of set.files) {
    if (isFormatted(file)) continue
    // Writing would silently drop the duplicates: leave those files for a human.
    if (write && file.duplicates.length === 0) {
      writeFileSync(file.path, formatTranslationFile(file), 'utf8')
      formatted++
    } else if (!write) {
      errors.push(`${name(file.path)}: not formatted (run "npm run i18n")`)
    }
  }
}

if (client && server) {
  const clientNamespaces = new Set(client.files.map((f) => f.namespace))
  for (const ns of new Set(server.files.map((f) => f.namespace))) {
    if (clientNamespaces.has(ns)) errors.push(`namespace "${ns}" exists for both client and server`)
  }
}

if (errors.length > 0) {
  process.stderr.write(`${errors.join('\n')}\n${errors.length} translation problem(s).\n`)
  process.exit(1)
}

const count = sets.reduce((n, s) => n + s.files.length, 0)
process.stdout.write(
  write
    ? `Translations: ${count} file(s), ${formatted} reformatted, all valid.\n`
    : `Translations: ${count} file(s), formatted and valid.\n`,
)
