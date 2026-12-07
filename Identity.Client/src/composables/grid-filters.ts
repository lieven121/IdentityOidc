import type { MaybeRefOrGetter, Ref } from 'vue'

/** One choosable value of a filter. `aliases` are extra words it can be found by. */
export interface GridFilterOption {
  value: unknown
  label: string
  aliases?: string[]
}

/** An active filter, shown as a removable chip under GridFilterBar. */
export interface GridFilterChip {
  id: string
  label: string
  value: string
  icon?: string
}

/** A filter reachable as `#key:value` from the GridFilterBar search box. */
export interface GridSearchToken {
  /** Lowercase, no spaces or colons. */
  key: string
  label: string
  icon?: string
  /** The values to suggest. Leave out for a free-text filter (the typed term is the value). */
  options?: GridFilterOption[]
}

/** The `#key:term` being typed at the end of the search text. */
export interface SearchFragment {
  start: number
  end: number
  /** null while the filter name itself is still being typed (`#st`). */
  key: string | null
  term: string
}

// A `#` at the start or after a space, up to the end of the text: `#`, `#sta`, `#status:act`.
const FRAGMENT = /(^|\s)#([\w.-]*)(?::(\S*))?$/

export function parseSearchFragment(text: string): SearchFragment | null {
  const match = FRAGMENT.exec(text ?? '')
  if (!match) return null
  const start = match.index + match[1]!.length
  const hasColon = match[3] !== undefined
  return {
    start,
    end: text.length,
    key: hasColon ? match[2]! : null,
    term: hasColon ? match[3]! : match[2]!,
  }
}

export function replaceSearchFragment(
  text: string,
  fragment: SearchFragment,
  replacement: string,
): string {
  return text.slice(0, fragment.start) + replacement + text.slice(fragment.end)
}

const wordsOf = (option: GridFilterOption) =>
  [option.label, String(option.value), ...(option.aliases ?? [])].map((w) => w.toLowerCase())

export function matchesTerm(option: GridFilterOption, term: string): boolean {
  const needle = term.trim().toLowerCase()
  return !needle || wordsOf(option).some((word) => word.includes(needle))
}

/** The option a typed term means: an exact match, else the only one starting with it. */
export function resolveOption(
  options: GridFilterOption[],
  term: string,
): GridFilterOption | undefined {
  const needle = term.trim().toLowerCase()
  if (!needle) return undefined
  const exact = options.find((o) => wordsOf(o).includes(needle))
  if (exact) return exact
  const prefixed = options.filter((o) => wordsOf(o).some((w) => w.startsWith(needle)))
  return prefixed.length === 1 ? prefixed[0] : undefined
}

/** One filter of a grid, bound to the ref that holds its value. */
export interface GridFilterDefinition<T = unknown> {
  key: string
  label: string
  icon?: string
  model: Ref<T>
  /** The "no filter" value that Clear all goes back to. */
  empty: T
  options?: MaybeRefOrGetter<GridFilterOption[]>
  /** Text of the chip; defaults to the option label(s) or the value itself. */
  format?: (value: T) => string
  /** Offer `#key:` in the search box (default true; dates and the like set false). */
  token?: boolean
}

const isArrayValue = (value: unknown): value is unknown[] => Array.isArray(value)
const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b)

/**
 * The state GridFilterBar shows: the active count, a chip per active filter, the `#key:` tokens
 * and the clear, reset and apply handlers. The values the filters have when this is called are
 * what Reset goes back to (e.g. a status taken from the route query).
 */
export function useGridFilters(definitions: GridFilterDefinition<any>[]) {
  const initial = new Map(definitions.map((d) => [d.key, structuredClone(toRaw(d.model.value))]))

  const optionsOf = (d: GridFilterDefinition) => (d.options ? toValue(d.options) : undefined)

  const labelOf = (d: GridFilterDefinition, value: unknown) =>
    optionsOf(d)?.find((o) => same(o.value, value))?.label ?? String(value)

  const isActive = (d: GridFilterDefinition) => !same(d.model.value, d.empty)

  const activeCount = computed(() => definitions.filter(isActive).length)

  const chips = computed<GridFilterChip[]>(() =>
    definitions.filter(isActive).map((d) => {
      const value = d.model.value
      return {
        id: d.key,
        label: d.label,
        icon: d.icon,
        value: d.format
          ? d.format(value)
          : isArrayValue(value)
            ? value.map((v) => labelOf(d, v)).join(', ')
            : labelOf(d, value),
      }
    }),
  )

  const searchTokens = computed<GridSearchToken[]>(() =>
    definitions
      .filter((d) => d.token !== false)
      .map((d) => ({ key: d.key, label: d.label, icon: d.icon, options: optionsOf(d) })),
  )

  const canReset = computed(() => definitions.some((d) => !same(initial.get(d.key), d.empty)))

  const clearChip = (key: string) => {
    const d = definitions.find((x) => x.key === key)
    if (d) d.model.value = structuredClone(toRaw(d.empty))
  }

  const clear = () => definitions.forEach((d) => clearChip(d.key))

  const reset = () =>
    definitions.forEach((d) => (d.model.value = structuredClone(initial.get(d.key))))

  /** A value picked from the search box: added to a multi-value filter, else set. */
  const applyToken = (key: string, value: unknown) => {
    const d = definitions.find((x) => x.key === key)
    if (!d) return
    if (isArrayValue(d.model.value)) {
      if (!d.model.value.some((v) => same(v, value))) d.model.value = [...d.model.value, value]
    } else {
      d.model.value = value
    }
  }

  return { activeCount, chips, searchTokens, canReset, clear, clearChip, reset, applyToken }
}
