<script setup lang="ts">
import { RouterLink, type RouteLocationRaw } from 'vue-router'

/** A number with a label, for dashboards. With `to` the whole tile is a link (e.g. a filtered list). */
const props = withDefaults(
  defineProps<{
    label: string
    value: number | string | null | undefined
    /** A Font Awesome class. */
    icon?: string
    severity?: 'primary' | 'success' | 'info' | 'warn' | 'danger' | 'secondary'
    hint?: string
    to?: RouteLocationRaw
    loading?: boolean
  }>(),
  {
    icon: undefined,
    severity: 'primary',
    hint: undefined,
    to: undefined,
    loading: false,
  },
)

const display = computed(() => props.value ?? '–')
</script>

<template>
  <component
    :is="to ? RouterLink : 'div'"
    :to="to"
    class="stat-tile"
    :class="[`severity-${severity}`, { link: !!to }]"
  >
    <div v-if="icon" class="stat-icon" aria-hidden="true"><i :class="icon"></i></div>
    <div class="stat-text">
      <span class="stat-label">{{ label }}</span>
      <Skeleton v-if="loading" width="3rem" height="1.75rem" />
      <span v-else class="stat-value">{{ display }}</span>
      <small v-if="hint" class="stat-hint">{{ hint }}</small>
    </div>
  </component>
</template>

<style lang="scss" scoped>
.stat-tile {
  --tile-color: var(--p-primary-color);
  display: flex;
  align-items: center;
  gap: 0.9rem;
  padding: 1rem 1.1rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-content-border-radius, 6px);
  color: inherit;
  text-decoration: none;
  min-width: 0;

  &.link {
    cursor: pointer;
    transition:
      border-color 0.15s,
      box-shadow 0.15s;

    &:hover,
    &:focus-visible {
      border-color: var(--tile-color);
      box-shadow: 0 1px 6px rgb(0 0 0 / 8%);
    }
  }

  &.severity-success {
    --tile-color: var(--p-green-500);
  }
  &.severity-info {
    --tile-color: var(--p-sky-500);
  }
  &.severity-warn {
    --tile-color: var(--p-orange-500);
  }
  &.severity-danger {
    --tile-color: var(--p-red-500);
  }
  &.severity-secondary {
    --tile-color: var(--p-slate-500);
  }
}

.stat-icon {
  display: grid;
  place-items: center;
  width: 2.5rem;
  height: 2.5rem;
  flex-shrink: 0;
  border-radius: 50%;
  background: color-mix(in srgb, var(--tile-color) 14%, transparent);
  color: var(--tile-color);
  font-size: 1.15rem;
}

.stat-text {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.stat-label {
  color: var(--p-text-muted-color);
  font-size: 0.85rem;
}

.stat-value {
  font-size: 1.6rem;
  font-weight: 600;
  line-height: 1.2;
}

.stat-hint {
  color: var(--p-text-muted-color);
}
</style>
