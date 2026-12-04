/** Served by the translations() plugin in vite/translations.ts from Translations/ (repo root). */
declare module 'virtual:translations' {
  /** namespace -> key -> text, for one language. */
  export type TranslationBundle = Record<string, Record<string, string>>

  /** The language folders, the default first. */
  export const languages: string[]
  export const defaultLanguage: string
  export function loadTranslations(language: string): Promise<TranslationBundle>
}
