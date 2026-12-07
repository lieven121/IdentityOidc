<script setup lang="ts">
/**
 * A single line of tags for a compact grid cell: the first `max` items, then a "+N" tag whose
 * tooltip lists the rest. Shows `empty` (muted) when there are no items.
 */
const props = withDefaults(
  defineProps<{
    items?: string[] | null
    max?: number
    severity?: string
    icon?: string
    empty?: string
  }>(),
  { items: () => [], max: 3, severity: 'secondary', icon: undefined, empty: undefined },
)

const list = computed(() => props.items ?? [])
const shown = computed(() => list.value.slice(0, props.max))
const rest = computed(() => list.value.slice(props.max))
</script>

<template>
  <span class="tag-list">
    <Tag v-for="item in shown" :key="item" :value="item" :severity="severity" :icon="icon" />
    <Tag
      v-if="rest.length"
      v-tooltip.top="rest.join(', ')"
      :value="`+${rest.length}`"
      severity="contrast"
      class="tag-more"
    />
    <span v-if="list.length === 0 && empty" class="tag-list-empty">{{ empty }}</span>
  </span>
</template>

<style lang="scss" scoped>
.tag-list {
  display: inline-flex;
  flex-wrap: nowrap;
  align-items: center;
  gap: 0.25rem;
  max-width: 100%;
  overflow: hidden;
}

.tag-more {
  cursor: default;
}

.tag-list-empty {
  color: var(--p-text-muted-color);
  font-size: 0.8rem;
  white-space: nowrap;
}
</style>
