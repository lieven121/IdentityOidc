import i18next from 'i18next'
import I18NextVue from 'i18next-vue'
import type { App, Plugin } from 'vue'
import {
  defaultLanguage,
  languages,
  loadTranslations,
  type TranslationBundle,
} from 'virtual:translations'

/**
 * i18next with the texts of Translations/{language}/*.json (repo root), served by the
 * translations() plugin in vite/translations.ts. Keys are flat ("password.title"), so the key
 * separator is off; "common:cancel" picks another namespace. See .github/skills/i18n/SKILL.md.
 */

const storageKey = 'language'

/** The current language, reactive. */
export const currentLanguage = ref(defaultLanguage)

/** The languages whose bundle is in i18next (the HMR update only refreshes those). */
const loadedLanguages = new Set<string>()

const readStoredLanguage = (): string | null => {
  try {
    return localStorage.getItem(storageKey)
  } catch {
    return null
  }
}

const storeLanguage = (language: string) => {
  try {
    localStorage.setItem(storageKey, language)
  } catch {
    // Storage unavailable (private mode): the choice lasts for this page only.
  }
}

/**
 * The supported language for a culture code: an exact match (case-insensitive), else the first
 * language with the same two-letter language (fr-FR -> fr-BE). Null when none.
 */
export function matchLanguage(culture: string | null | undefined): string | null {
  if (!culture) return null
  const lower = culture.toLowerCase()
  const exact = languages.find((l) => l.toLowerCase() === lower)
  if (exact) return exact
  const neutral = lower.split('-')[0]
  return languages.find((l) => l.toLowerCase().startsWith(`${neutral}-`)) ?? null
}

/** Stored choice, then the browser languages, then the default. */
function initialLanguage(): string {
  const stored = matchLanguage(readStoredLanguage())
  if (stored) return stored
  const browser = navigator.languages?.length ? navigator.languages : [navigator.language]
  for (const culture of browser) {
    const match = matchLanguage(culture)
    if (match) return match
  }
  return defaultLanguage
}

function addBundle(language: string, bundle: TranslationBundle) {
  for (const [ns, data] of Object.entries(bundle)) {
    i18next.addResourceBundle(language, ns, data, true, true)
  }
}

async function loadLanguage(language: string) {
  if (loadedLanguages.has(language)) return
  addBundle(language, await loadTranslations(language))
  loadedLanguages.add(language)
}

function applyLanguage(language: string) {
  currentLanguage.value = language
  document.documentElement.lang = language
}

/** Switches the language and remembers it in this browser. */
export async function setLanguage(language: string) {
  const match = matchLanguage(language)
  if (!match) return
  await loadLanguage(match)
  await i18next.changeLanguage(match)
  storeLanguage(match)
  applyLanguage(match)
}

/** Initialises i18next and loads the starting language (and the default, the fallback). */
export async function initI18n() {
  const language = initialLanguage()
  await i18next.init({
    lng: language,
    fallbackLng: defaultLanguage,
    supportedLngs: languages,
    resources: {},
    partialBundledLanguages: true,
    ns: [],
    defaultNS: 'common',
    fallbackNS: 'common',
    keySeparator: false,
    nsSeparator: ':',
    // Vue escapes interpolations itself.
    interpolation: { escapeValue: false },
  })
  await Promise.all([loadLanguage(language), loadLanguage(defaultLanguage)])
  applyLanguage(language)
}

// Dev: a saved translation file arrives as new bundles of every language (vite/translations.ts).
// Replacing the bundles emits i18next's "added" event, on which i18next-vue re-renders.
if (import.meta.hot) {
  import.meta.hot.on('translations:update', (bundles: Record<string, TranslationBundle>) => {
    for (const [language, bundle] of Object.entries(bundles)) {
      if (!loadedLanguages.has(language)) continue
      // Drop removed keys and namespaces too.
      for (const ns of Object.keys(i18next.store.data[language] ?? {})) {
        if (!(ns in bundle)) i18next.removeResourceBundle(language, ns)
      }
      for (const [ns, data] of Object.entries(bundle)) {
        i18next.removeResourceBundle(language, ns)
        i18next.addResourceBundle(language, ns, data, true, true)
      }
    }
  })
}

const I18nPlugin: Plugin = {
  install: (app: App) => {
    app.use(I18NextVue, { i18next })
  },
}

export default I18nPlugin
