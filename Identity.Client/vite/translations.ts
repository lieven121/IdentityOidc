import type { Plugin } from 'vite-plus'
import {
  buildBundle,
  clientTranslationsDir,
  defaultTranslationLanguage,
  readTranslationLanguages,
  readTranslationSet,
  validateTranslationSet,
} from './translations-core'

const indexId = 'virtual:translations'
const prefix = `${indexId}/`
const resolvedIndexId = `\0${indexId}`
const resolvedPrefix = `\0${prefix}`

const normalize = (path: string) => path.replace(/\\/g, '/').toLowerCase()

/** `virtual:translations`: the languages (the folders) and a lazy loader per language. */
function indexModule(languages: string[]): string {
  const loaders = languages
    .map((l) => `  ${JSON.stringify(l)}: () => import(${JSON.stringify(prefix + l)}),`)
    .join('\n')
  return [
    `export const languages = ${JSON.stringify(languages)};`,
    `export const defaultLanguage = ${JSON.stringify(defaultTranslationLanguage)};`,
    `const loaders = {\n${loaders}\n};`,
    'export async function loadTranslations(language) {',
    '  const loader = loaders[language];',
    '  if (!loader) throw new Error(`No translations for language ${language}`);',
    '  return (await loader()).default;',
    '}',
  ].join('\n')
}

/**
 * Serves `Translations/{language}/*.json` (repo root). The languages are the folders:
 * - `virtual:translations` exports `languages`, `defaultLanguage` and `loadTranslations(language)`;
 * - `virtual:translations/nl-BE` (imported by the loader) is `{ namespace: { key: text } }`.
 * Imported dynamically, each language is its own content-hashed chunk: cached forever by the
 * browser, and a new deploy with changed texts gets a new file name. `Translations/server/` is
 * backend-only and not included. A rule violation (see translations-core.ts) fails the build; in
 * dev it is shown as an error.
 */
export function translations(): Plugin {
  return {
    name: 'identity-translations',

    resolveId(id) {
      return id === indexId || id.startsWith(prefix) ? `\0${id}` : undefined
    },

    load(id) {
      // No addWatchFile on the folder: Vite treats watch files as imports and cannot resolve a
      // folder. configureServer watches it and reloads this module when a language folder changes.
      if (id === resolvedIndexId) return indexModule(readTranslationLanguages())
      if (!id.startsWith(resolvedPrefix)) return undefined

      const language = id.slice(resolvedPrefix.length)
      const set = readTranslationSet(clientTranslationsDir)
      if (!set.languages.includes(language)) {
        this.error(`Unknown translation language "${language}"`)
      }

      // Every language's files: completeness is checked across languages.
      set.files.forEach((file) => this.addWatchFile(file.path))
      const errors = validateTranslationSet(set)
      if (errors.length > 0) {
        this.error(`Translation errors:\n  ${errors.join('\n  ')}`)
      }

      return `export default ${JSON.stringify(buildBundle(set, language))};`
    },

    // The language modules watch the JSON files (addWatchFile) and nothing accepts their updates,
    // so Vite would reload the page; configureServer below sends the update instead.
    handleHotUpdate({ file }) {
      const path = normalize(file)
      const root = normalize(clientTranslationsDir)
      return path.startsWith(`${root}/`) && path.endsWith('.json') ? [] : undefined
    },

    /**
     * New, changed or deleted client files in dev: no page reload. The new bundles of every
     * language go to the browser as the custom event `translations:update`; src/plugins/i18n.ts
     * swaps them into i18next and the components re-render with the new texts (state is kept).
     * A rule violation shows Vite's error overlay; the first valid save after it reloads the page
     * to clear the overlay. A language folder added or removed reloads the page as well.
     */
    configureServer(server) {
      server.watcher.add(clientTranslationsDir)
      const root = normalize(clientTranslationsDir)
      let languages = readTranslationLanguages()
      let showingError = false

      const invalidate = (id: string) => {
        const module = server.moduleGraph.getModuleById(id)
        if (module) server.moduleGraph.invalidateModule(module)
      }

      const update = (path: string) => {
        const file = normalize(path)
        if (!file.startsWith(`${root}/`) || file.startsWith(`${root}/server/`)) return

        const current = readTranslationLanguages()
        const languagesChanged = current.join() !== languages.join()
        if (!file.endsWith('.json') && !languagesChanged) return

        // The next import (a language not loaded yet, or a page reload) gets the new texts too.
        for (const language of new Set([...languages, ...current])) {
          invalidate(`${resolvedPrefix}${language}`)
        }

        let errors: string[]
        let set: ReturnType<typeof readTranslationSet> | undefined
        try {
          set = readTranslationSet(clientTranslationsDir, current)
          errors = validateTranslationSet(set)
        } catch (error) {
          errors = [(error as Error).message]
        }

        if (errors.length > 0 || !set) {
          showingError = true
          server.ws.send({
            type: 'error',
            err: { message: `Translation errors:\n  ${errors.join('\n  ')}`, stack: '' },
          })
          return
        }

        if (showingError || languagesChanged) {
          showingError = false
          languages = current
          invalidate(resolvedIndexId)
          server.ws.send({ type: 'full-reload' })
          return
        }

        const bundles = Object.fromEntries(
          set.languages.map((language) => [language, buildBundle(set, language)]),
        )
        server.ws.send({ type: 'custom', event: 'translations:update', data: bundles })
      }

      for (const event of ['add', 'unlink', 'change', 'addDir', 'unlinkDir'] as const) {
        server.watcher.on(event, update)
      }
    },
  }
}
