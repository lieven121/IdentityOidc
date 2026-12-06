<script setup lang="ts">
/**
 * A wrapping row of filters: a search box (when v-model:search is bound), the default slot for
 * other filters (Select, DatePicker, ...) and an `end` slot pushed to the right (refresh,
 * export). Give filters the class "filter-field" for a consistent width.
 */
const search = defineModel<string>('search')

withDefaults(
  defineProps<{
    searchPlaceholder?: string
    /** Show the search box (default: when v-model:search is bound). */
    searchable?: boolean
  }>(),
  { searchPlaceholder: undefined, searchable: undefined },
)

defineSlots<{
  default?(): unknown
  end?(): unknown
}>()

const { t } = useTranslation('admin')
</script>

<template>
  <div class="filter-bar">
    <InputGroup v-if="searchable ?? search !== undefined" class="filter-search">
      <InputGroupAddon>
        <i class="fa-duotone fa-magnifying-glass" aria-hidden="true"></i>
      </InputGroupAddon>
      <InputText
        v-model="search"
        :placeholder="searchPlaceholder ?? t('filter.search')"
        :aria-label="searchPlaceholder ?? t('filter.search')"
      />
      <InputGroupAddon v-if="search">
        <Button
          icon="fa-duotone fa-xmark"
          text
          rounded
          severity="secondary"
          :aria-label="t('filter.clear-search')"
          @click="search = ''"
        />
      </InputGroupAddon>
    </InputGroup>
    <slot />
    <div v-if="$slots.end" class="filter-end">
      <slot name="end" />
    </div>
  </div>
</template>

<style lang="scss" scoped>
.filter-bar {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;

  .filter-search {
    flex: 2 1 16rem;
    min-width: 0;
  }

  :slotted(.filter-field) {
    flex: 1 1 10rem;
    min-width: 9rem;
  }

  .filter-end {
    display: flex;
    gap: 0.5rem;
    margin-left: auto;
  }
}

@media (max-width: 640px) {
  .filter-bar .filter-end {
    width: 100%;
    justify-content: flex-end;
  }
}
</style>
