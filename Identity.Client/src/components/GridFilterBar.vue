<script setup lang="ts">
import type { GridFilterOption, GridFilterChip, GridSearchToken } from '@/composables/grid-filters'
import {
  matchesTerm,
  parseSearchFragment,
  replaceSearchFragment,
  resolveOption,
} from '@/composables/grid-filters'

const props = withDefaults(
  defineProps<{
    /** Drives the badge on the Filters button. Usually `activeCount` from useGridFilters. */
    activeCount?: number
    /** Active filters, shown as removable chips under the bar. */
    chips?: GridFilterChip[]
    /** Filters reachable as `#key:value` from the search box. `searchTokens` from useGridFilters. */
    tokens?: GridSearchToken[]
    /** Rows after filtering / rows in total. Both are needed for the "12 of 84" readout. */
    resultCount?: number
    totalCount?: number
    showSearch?: boolean
    searchPlaceholder?: string
    title?: string
    /** Set false for a grid that only wants the search box and the count. */
    hasPanel?: boolean
    /** Shows "Reset" beside "Clear all" — for grids whose defaults narrow the view themselves. */
    canReset?: boolean
  }>(),
  {
    activeCount: 0,
    canReset: false,
    showSearch: true,
    searchPlaceholder: undefined,
    title: undefined,
    hasPanel: true,
  },
)

const emit = defineEmits<{
  clear: []
  reset: []
  clearChip: [id: string]
  applyToken: [key: string, value: unknown]
}>()

const search = defineModel<string>('search', { default: '' })

const { t } = useTranslation('common')
const panelTitle = computed(() => props.title ?? t('grid-filter.title'))

// Popover on desktop, bottom sheet on a phone. One breakpoint, one code path per side.
const { width } = useWindowSize()
const isCompact = computed(() => width.value < 768)

const popover = useTemplateRef('popover')
const drawerVisible = ref(false)

function togglePanel(event: Event) {
  if (isCompact.value) drawerVisible.value = true
  else popover.value?.toggle(event)
}

// Rotating the device mid-filter would otherwise leave an orphaned overlay behind.
watch(isCompact, () => {
  drawerVisible.value = false
  popover.value?.hide()
})

function clearAll() {
  emit('clear')
  drawerVisible.value = false
  popover.value?.hide()
}

function resetToDefaults() {
  emit('reset')
  drawerVisible.value = false
  popover.value?.hide()
}

const hasChips = computed(() => (props.chips?.length ?? 0) > 0)
// The row survives a "Clear all" whenever there is still a Reset to offer — otherwise the way back
// to the default view would vanish with the last chip.
const showChipRow = computed(() => hasChips.value || props.canReset)
const showCount = computed(() => props.resultCount != null && props.totalCount != null)

// ── `#key:value` search tokens ──────────────────────────────────────────────────────────────────
// GitHub-style: `#` lists the filters, `#status:` lists that filter's values, and picking one moves
// it out of the text and into the filter state as a chip. Plain words stay plain free-text search.
const MAX_SUGGESTIONS = 8

interface Suggestion {
  /** What typing this one does: name a filter, or set its value. */
  kind: 'key' | 'value'
  label: string
  /** Which filter it belongs to — shown as the prefix on a value row. */
  context?: string
  icon?: string
  token: GridSearchToken
  option?: GridFilterOption
  /** Free-text tokens have no options, so the typed term is the value. */
  raw?: string
}

const searchInput = useTemplateRef<{ $el: HTMLInputElement } | HTMLInputElement>('searchInput')
const suggestionsOpen = ref(false)
const highlighted = ref(0)

const hasTokens = computed(() => (props.tokens?.length ?? 0) > 0)

// The input holds what the user typed; the model holds only the free-text part of it. Without the
// split, a half-typed `#role:` would be searched for literally and empty the grid mid-token.
const draft = ref(search.value ?? '')

function freeTextOf(text: string): string {
  const frag = hasTokens.value ? parseSearchFragment(text) : null
  return frag ? replaceSearchFragment(text, frag, '') : text
}

watch(draft, (value) => {
  search.value = freeTextOf(value)
})
watch(search, (value) => {
  // Only follow changes that came from outside (a clear, or restored state) — not our own writes.
  if ((value ?? '') !== freeTextOf(draft.value)) draft.value = value ?? ''
})

const fragment = computed(() => (hasTokens.value ? parseSearchFragment(draft.value) : null))

const suggestions = computed<Suggestion[]>(() => {
  const frag = fragment.value
  const tokens = props.tokens
  if (!frag || !tokens?.length) return []

  // Still naming the filter: `#`, `#st`, …
  if (frag.key == null) {
    return tokens
      .filter(
        (t) =>
          !frag.term ||
          t.key.includes(frag.term.toLowerCase()) ||
          t.label.toLowerCase().includes(frag.term.toLowerCase()),
      )
      .slice(0, MAX_SUGGESTIONS)
      .map((token) => ({
        kind: 'key' as const,
        label: `#${token.key}:`,
        context: token.label,
        icon: token.icon,
        token,
      }))
  }

  const token = tokens.find((t) => t.key === frag.key!.toLowerCase())
  if (!token) return []

  // Free-text filter: whatever was typed is the value.
  if (!token.options) {
    if (!frag.term) return []
    return [
      {
        kind: 'value',
        label: frag.term,
        context: token.label,
        icon: token.icon,
        token,
        raw: frag.term,
      },
    ]
  }

  return token.options
    .filter((option) => matchesTerm(option, frag.term))
    .slice(0, MAX_SUGGESTIONS)
    .map((option) => ({
      kind: 'value' as const,
      label: option.label || String(option.value),
      context: token.label,
      icon: token.icon,
      token,
      option,
    }))
})

// Reopen on every new fragment, and keep the highlight in range as the list narrows.
watch(fragment, (frag) => {
  suggestionsOpen.value = !!frag
  highlighted.value = 0
})
watch(suggestions, (list) => {
  if (highlighted.value >= list.length) highlighted.value = 0
})

const showSuggestions = computed(() => suggestionsOpen.value && suggestions.value.length > 0)

function focusSearch() {
  const el = searchInput.value
  const input = (el && '$el' in el ? el.$el : el) as HTMLInputElement | undefined
  input?.focus()
}

function choose(suggestion: Suggestion) {
  const frag = fragment.value
  if (!frag) return

  if (suggestion.kind === 'key') {
    // Complete the name and keep the list open on that filter's values.
    draft.value = replaceSearchFragment(draft.value, frag, `#${suggestion.token.key}:`)
    suggestionsOpen.value = true
    highlighted.value = 0
    nextTick(focusSearch)
    return
  }

  // A value belongs in the filter state, not in the text box.
  const value = suggestion.option ? suggestion.option.value : suggestion.raw
  emit('applyToken', suggestion.token.key, value)
  draft.value = replaceSearchFragment(draft.value, frag, '')
  suggestionsOpen.value = false
  nextTick(focusSearch)
}

/** Enter without touching the arrow keys: take the typed term at face value if it resolves. */
function commitTypedFragment(): boolean {
  const frag = fragment.value
  if (!frag?.key) return false

  const token = props.tokens?.find((t) => t.key === frag.key!.toLowerCase())
  if (!token) return false

  const value = token.options ? resolveOption(token.options, frag.term)?.value : frag.term.trim()
  if (value == null || value === '') return false

  emit('applyToken', token.key, value)
  draft.value = replaceSearchFragment(draft.value, frag, '')
  suggestionsOpen.value = false
  return true
}

function onSearchKeydown(event: KeyboardEvent) {
  if (!hasTokens.value) return

  if (event.key === 'Escape') {
    if (!suggestionsOpen.value) return
    suggestionsOpen.value = false
    event.stopPropagation()
    return
  }

  if (!showSuggestions.value) {
    if (event.key === 'Enter' && commitTypedFragment()) event.preventDefault()
    return
  }

  switch (event.key) {
    case 'ArrowDown':
      event.preventDefault()
      highlighted.value = (highlighted.value + 1) % suggestions.value.length
      break
    case 'ArrowUp':
      event.preventDefault()
      highlighted.value =
        (highlighted.value - 1 + suggestions.value.length) % suggestions.value.length
      break
    case 'Enter':
    case 'Tab': {
      const picked = suggestions.value[highlighted.value]
      if (!picked) return
      event.preventDefault()
      choose(picked)
      break
    }
  }
}
</script>

<template>
  <div class="grid-filter-bar">
    <div class="bar-row">
      <!-- The fa icon sits *inside* InputIcon: `.fad` sets position: relative, which would
                 otherwise beat PrimeVue's layered `.p-inputicon { position: absolute }`. -->
      <div v-if="showSearch" class="search">
        <IconField>
          <InputIcon><i class="fad fa-magnifying-glass" /></InputIcon>
          <InputText
            ref="searchInput"
            v-model="draft"
            :placeholder="searchPlaceholder ?? t('grid-filter.search')"
            :aria-label="searchPlaceholder ?? t('grid-filter.search')"
            autocomplete="off"
            @keydown="onSearchKeydown"
            @focus="suggestionsOpen = !!fragment"
            @blur="suggestionsOpen = false"
          />
          <InputIcon
            v-if="draft"
            class="clear-search"
            :aria-label="t('grid-filter.clear-search')"
            @click="draft = ''"
            ><i class="fad fa-circle-xmark"
          /></InputIcon>
        </IconField>

        <!-- mousedown, not click: blur fires first and would close the list under the cursor. -->
        <ul v-if="showSuggestions" class="suggestions">
          <li
            v-for="(suggestion, index) in suggestions"
            :key="suggestion.kind + suggestion.label"
            class="suggestion"
            :class="{ highlighted: index === highlighted }"
            @mousedown.prevent="choose(suggestion)"
            @mouseenter="highlighted = index"
          >
            <i v-if="suggestion.icon" :class="suggestion.icon" />
            <span class="suggestion-label">{{ suggestion.label }}</span>
            <!-- Only while naming a filter: once the input reads `#role:`, repeating
                             "Role" on every value row is noise. -->
            <span
              v-if="suggestion.kind === 'key' && suggestion.context"
              class="suggestion-context"
              >{{ suggestion.context }}</span
            >
          </li>
        </ul>
      </div>

      <Button
        v-if="hasPanel"
        class="filter-toggle"
        :class="{ 'has-filters': activeCount > 0 }"
        severity="secondary"
        outlined
        @click="togglePanel"
      >
        <i class="fad fa-filter" />
        <span class="filter-toggle-label">{{ panelTitle }}</span>
        <!-- Inline, not an OverlayBadge: the button clips its own overflow, so a badge
                     hanging off the corner gets cut in half at this button padding. -->
        <Badge v-if="activeCount" :value="activeCount" severity="contrast" class="filter-badge" />
      </Button>

      <slot name="actions" />

      <span v-if="showCount" class="result-count">{{
        t('grid-filter.count', { count: resultCount, total: totalCount })
      }}</span>
    </div>

    <!-- What is active stays visible without opening the panel, and each chip clears its own filter. -->
    <div v-if="showChipRow" class="chip-row">
      <button
        v-for="chip in chips"
        :key="chip.id"
        type="button"
        class="filter-chip"
        :title="t('grid-filter.remove-chip', { label: chip.label })"
        @click="emit('clearChip', chip.id)"
      >
        <i v-if="chip.icon" :class="chip.icon" />
        <span class="chip-label">{{ chip.label }}:</span>
        <span class="chip-value">{{ chip.value }}</span>
        <i class="fad fa-xmark chip-remove" />
      </button>

      <Button
        v-if="hasChips"
        :label="t('grid-filter.clear-all')"
        severity="secondary"
        text
        class="clear-all"
        @click="clearAll"
      />

      <Button
        v-if="canReset"
        :label="t('grid-filter.reset')"
        severity="secondary"
        text
        class="clear-all"
        v-tooltip.top="t('grid-filter.reset.tooltip')"
        @click="resetToDefaults"
      />
    </div>

    <Popover v-if="!isCompact" ref="popover" class="grid-filter-popover">
      <div class="grid-filter-panel">
        <div class="panel-header">
          <span><i class="fad fa-filter" /> {{ panelTitle }}</span>
          <div class="panel-header-actions">
            <Button
              v-if="canReset"
              :label="t('grid-filter.reset')"
              severity="secondary"
              text
              v-tooltip.top="t('grid-filter.reset.tooltip')"
              @click="resetToDefaults"
            />
            <Button
              :label="t('grid-filter.clear-all')"
              severity="secondary"
              text
              :style="{ visibility: activeCount > 0 ? 'visible' : 'hidden' }"
              @click="clearAll"
            />
          </div>
        </div>
        <div class="panel-body">
          <slot />
        </div>
      </div>
    </Popover>

    <Drawer v-else v-model:visible="drawerVisible" position="bottom" class="grid-filter-drawer">
      <template #header>
        <span class="drawer-title"><i class="fad fa-filter" /> {{ panelTitle }}</span>
      </template>

      <div class="grid-filter-panel">
        <div class="panel-body">
          <slot />
        </div>
      </div>

      <template #footer>
        <div class="drawer-footer">
          <Button
            :label="t('grid-filter.clear-all')"
            severity="secondary"
            text
            :disabled="activeCount === 0"
            @click="clearAll"
          />
          <Button
            v-if="canReset"
            :label="t('grid-filter.reset')"
            severity="secondary"
            text
            @click="resetToDefaults"
          />
          <Button :label="t('done')" severity="success" @click="drawerVisible = false" />
        </div>
      </template>
    </Drawer>
  </div>
</template>

<style lang="scss" scoped>
.grid-filter-bar {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  min-width: 0;

  .bar-row {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.5rem;
    min-width: 0;
  }

  // Shrinks with the viewport instead of forcing the page wider.
  .search {
    position: relative;
    flex: 1 1 12rem;
    min-width: 0;
    max-width: 24rem;

    :deep(.p-inputtext) {
      width: 100%;
    }

    .clear-search {
      pointer-events: auto;
      cursor: pointer;
    }
  }

  .suggestions {
    position: absolute;
    z-index: 1100;
    inset-inline: 0;
    top: calc(100% + 0.25rem);
    margin: 0;
    padding: 0.25rem;
    list-style: none;
    background: var(--p-overlay-popover-background, var(--p-content-background));
    border: 1px solid var(--p-content-border-color);
    border-radius: var(--p-content-border-radius);
    box-shadow: var(--p-overlay-popover-shadow, 0 4px 12px rgb(0 0 0 / 15%));
    max-height: 16rem;
    overflow-y: auto;
  }

  .suggestion {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.35rem 0.5rem;
    border-radius: var(--p-content-border-radius);
    cursor: pointer;
    font-size: var(--font-size-base);

    &.highlighted {
      background: var(--p-content-hover-background);
    }

    i {
      color: var(--p-text-muted-color);
      font-size: var(--font-size-xs);
    }

    .suggestion-label {
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .suggestion-context {
      margin-left: auto;
      color: var(--p-text-muted-color);
      font-size: var(--font-size-xs);
      white-space: nowrap;
    }
  }

  .filter-toggle {
    flex: 0 0 auto;
    gap: 0.4rem;

    &.has-filters {
      color: var(--p-primary-color);
      border-color: var(--p-primary-color);
    }
  }

  .filter-badge {
    min-width: 1.1rem;
    height: 1.1rem;
    line-height: 1.1rem;
    font-size: var(--font-size-xs);
    padding: 0 0.25rem;
  }

  .result-count {
    margin-left: auto;
    font-size: var(--font-size-base);
    color: var(--p-text-muted-color);
    white-space: nowrap;
  }

  .chip-row {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.35rem;
    min-width: 0;
  }

  .filter-chip {
    display: inline-flex;
    align-items: center;
    gap: 0.3rem;
    max-width: 100%;
    padding: 0.15rem 0.5rem;
    border: 1px solid var(--p-content-border-color);
    border-radius: 1rem;
    background: var(--p-content-background);
    color: var(--p-text-color);
    font-size: var(--font-size-xs);
    line-height: 1.4;
    cursor: pointer;

    &:hover {
      border-color: var(--p-primary-color);

      .chip-remove {
        color: var(--p-primary-color);
      }
    }

    .chip-label {
      color: var(--p-text-muted-color);
      white-space: nowrap;
    }

    .chip-value {
      font-weight: 600;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .chip-remove {
      font-size: var(--font-size-xs);
      color: var(--p-text-muted-color);
    }
  }

  .clear-all {
    padding: 0 0.4rem;
  }

  @media (max-width: 480px) {
    .filter-toggle-label {
      display: none;
    }
  }
}

.grid-filter-panel {
  display: flex;
  flex-direction: column;
  min-width: 0;

  .panel-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.5rem;
    padding: 0.5rem 1rem;
    border-bottom: 1px solid var(--p-content-border-color);
    font-weight: 600;
    font-size: var(--font-size-base);

    span {
      display: flex;
      align-items: center;
      gap: 0.5rem;

      i {
        color: var(--p-text-muted-color);
      }
    }

    .panel-header-actions {
      display: flex;
      align-items: center;
      gap: 0.15rem;
      flex: 0 0 auto;
    }
  }

  .panel-body {
    display: flex;
    flex-direction: column;
    padding: 0.75rem 1rem;
    min-width: 0;
  }
}

.drawer-title {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-weight: 600;

  i {
    color: var(--p-text-muted-color);
  }
}

.drawer-footer {
  display: flex;
  justify-content: space-between;
  gap: 0.5rem;
  width: 100%;
}
</style>

<style lang="scss">
.grid-filter-popover.p-popover {
  width: 24rem;
  max-width: calc(100vw - 2rem);

  .p-popover-content {
    padding: 0;
    max-height: min(32rem, 70vh);
    overflow-y: auto;
  }
}

.grid-filter-drawer.p-drawer {
  height: auto;
  max-height: 85vh;

  .p-drawer-content {
    overflow-y: auto;
  }
}
</style>
