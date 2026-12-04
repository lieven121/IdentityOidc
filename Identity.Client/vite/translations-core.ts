import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { basename, dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

/**
 * Parsing, validation and formatting of the translation files (repo root):
 *   Translations/{language}/{namespace}.json          bundled into the client
 *   Translations/server/{language}/{namespace}.json   embedded in the backend only
 * Each file is a flat object `{ "key": "text" }`. Used by the Vite plugin (vite/translations.ts)
 * and the format script (scripts/translations.ts). Plain TypeScript only: Node runs the script by
 * stripping types.
 */

/**
 * The languages are the folders: a folder named like a culture code (`nl-BE`) is a language, there
 * is no list to keep in sync. The client gets them from `virtual:translations`, the backend from
 * its embedded files. This is the language used when the browser has none stored (and the backend's
 * ServerTranslations.DefaultLanguage must match it).
 */
export const defaultTranslationLanguage = 'nl-BE'

const languagePattern = /^[a-z]{2}-[A-Z]{2}$/

/** Lowercase, dot-separated; a hyphen only inside a segment, for keys built from code values. */
const keyPattern = /^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)*$/

export const translationsRoot = join(
  dirname(fileURLToPath(import.meta.url)),
  '..',
  '..',
  'Translations',
)
export const clientTranslationsDir = translationsRoot
export const serverTranslationsDir = join(translationsRoot, 'server')

/** The client language folders, the default first, then alphabetical. */
export function readTranslationLanguages(): string[] {
  if (!existsSync(clientTranslationsDir)) return []
  return readdirSync(clientTranslationsDir, { withFileTypes: true })
    .filter((f) => f.isDirectory() && languagePattern.test(f.name))
    .map((f) => f.name)
    .sort((a, b) =>
      a === defaultTranslationLanguage ? -1 : b === defaultTranslationLanguage ? 1 : a < b ? -1 : 1,
    )
}

export interface TranslationFile {
  path: string
  language: string
  namespace: string
  /** Raw file text, as read. */
  text: string
  values: Record<string, unknown>
  /** Keys that occur more than once in the raw text (JSON.parse keeps only the last). */
  duplicates: string[]
}

/** One folder (client or server): every {language}/{namespace}.json below it. */
export interface TranslationSet {
  dir: string
  /** The client languages: the server folder must have exactly these too. */
  languages: string[]
  files: TranslationFile[]
  /** Folders that are not one of the languages (except `server` in the client folder). */
  unknownFolders: string[]
}

/** Reads one file; throws on invalid JSON or when it is not a JSON object. */
export function readTranslationFile(path: string): TranslationFile {
  const text = readFileSync(path, 'utf8')
  let data: unknown
  try {
    data = JSON.parse(text.replace(/^﻿/, ''))
  } catch (error) {
    throw new Error(`${path}: invalid JSON (${(error as Error).message})`, { cause: error })
  }
  if (typeof data !== 'object' || data === null || Array.isArray(data)) {
    throw new Error(`${path}: expected a JSON object { "key": "text" }`)
  }

  const seen = new Set<string>()
  const duplicates = new Set<string>()
  for (const match of text.matchAll(/^\s*"((?:[^"\\]|\\.)*)"\s*:/gm)) {
    const key = JSON.parse(`"${match[1]}"`) as string
    if (seen.has(key)) duplicates.add(key)
    seen.add(key)
  }

  return {
    path,
    language: basename(dirname(path)),
    namespace: basename(path, '.json'),
    text,
    values: data as Record<string, unknown>,
    duplicates: [...duplicates],
  }
}

export function readTranslationSet(
  dir: string,
  languages: string[] = readTranslationLanguages(),
): TranslationSet {
  const set: TranslationSet = { dir, languages, files: [], unknownFolders: [] }
  if (!existsSync(dir)) return set

  for (const folder of readdirSync(dir, { withFileTypes: true }).filter((f) => f.isDirectory())) {
    if (dir === clientTranslationsDir && folder.name === 'server') continue
    if (!languages.includes(folder.name)) {
      set.unknownFolders.push(folder.name)
      continue
    }
    const languageDir = join(dir, folder.name)
    for (const file of readdirSync(languageDir)
      .filter((f) => f.endsWith('.json'))
      .sort()) {
      set.files.push(readTranslationFile(join(languageDir, file)))
    }
  }
  return set
}

/**
 * Rule violations: unknown language folders, key format, duplicates, non-text or empty values, and
 * completeness: every namespace and every key exists in every language.
 */
export function validateTranslationSet(set: TranslationSet): string[] {
  const errors = set.unknownFolders.map((f) =>
    languagePattern.test(f)
      ? `${f}/: not a client language (add Translations/${f}/ first)`
      : `${f}/: not a language folder (name it like nl-BE)`,
  )
  if (!set.languages.includes(defaultTranslationLanguage)) {
    errors.push(`${defaultTranslationLanguage}/: the default language folder is missing`)
  }

  for (const file of set.files) {
    const where = `${file.language}/${file.namespace}`
    file.duplicates.forEach((key) => errors.push(`${where}:${key}: duplicate key`))
    for (const [key, value] of Object.entries(file.values)) {
      if (!keyPattern.test(key))
        errors.push(`${where}:${key}: keys are lowercase and dot-separated`)
      if (typeof value !== 'string') errors.push(`${where}:${key}: the value must be text`)
      else if (value.trim() === '') errors.push(`${where}:${key}: empty text`)
    }
  }

  const namespaces = [...new Set(set.files.map((f) => f.namespace))].sort()
  for (const ns of namespaces) {
    const byLanguage = new Map(
      set.files.filter((f) => f.namespace === ns).map((f) => [f.language, f] as const),
    )
    const allKeys = new Set([...byLanguage.values()].flatMap((f) => Object.keys(f.values)))
    for (const language of set.languages) {
      const file = byLanguage.get(language)
      if (!file) {
        errors.push(`${language}/${ns}.json: missing (the other languages have it)`)
        continue
      }
      for (const key of [...allKeys].sort()) {
        if (!(key in file.values)) errors.push(`${language}/${ns}:${key}: missing`)
      }
    }
  }

  return errors
}

/** The canonical text of a file: keys sorted (ordinal), 2-space indent, final newline. */
export function formatTranslationFile(file: TranslationFile): string {
  const eol = file.text.includes('\r\n') ? '\r\n' : '\n'
  const sorted = Object.fromEntries(
    Object.entries(file.values).sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0)),
  )
  return `${JSON.stringify(sorted, null, 2).replace(/\n/g, eol)}${eol}`
}

export function isFormatted(file: TranslationFile): boolean {
  const normalize = (s: string) => s.replace(/^﻿/, '').replace(/\r\n/g, '\n')
  return normalize(file.text) === normalize(formatTranslationFile(file))
}

/** namespace → key → text for one language. */
export function buildBundle(
  set: TranslationSet,
  language: string,
): Record<string, Record<string, string>> {
  const bundle: Record<string, Record<string, string>> = {}
  for (const file of set.files.filter((f) => f.language === language)) {
    bundle[file.namespace] = file.values as Record<string, string>
  }
  return bundle
}
