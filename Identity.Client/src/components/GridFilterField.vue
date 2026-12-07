<script setup lang="ts">
withDefaults(
  defineProps<{
    label: string
    icon?: string
    /** Label left, control right — for toggles and other controls that don't need the full width. */
    inline?: boolean
    hint?: string
  }>(),
  { inline: false },
)
</script>

<template>
  <div class="grid-filter-field" :class="{ inline }">
    <span class="field-label">
      <i v-if="icon" :class="icon" />
      {{ label }}
    </span>
    <div class="field-control">
      <slot />
    </div>
    <small v-if="hint" class="field-hint">{{ hint }}</small>
  </div>
</template>

<style lang="scss" scoped>
.grid-filter-field {
  display: flex;
  flex-direction: column;
  gap: var(--space-1);
  padding: var(--space-2) 0;
  min-width: 0;

  &:first-child {
    padding-top: 0;
  }

  &:last-child {
    padding-bottom: 0;
  }

  // Separation without a Divider per section — the panel stays one flat list of fields.
  & + .grid-filter-field {
    border-top: 1px solid var(--p-content-border-color);
  }

  &.inline {
    flex-direction: row;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;

    .field-control {
      flex: 0 0 auto;
    }
  }

  // Size, weight and colour come from the global field label rule (forms.scss).
  .field-label {
    display: flex;
    align-items: center;
    gap: var(--space-1);
  }

  // Every control in a stacked field is full width, so nothing can push the panel wider. Inline
  // fields are left at their own size: this rule is unlayered and so beats PrimeVue's layered
  // sizing, which would collapse a ToggleSwitch to a stripe.
  &:not(.inline) .field-control :deep(> *) {
    width: 100%;
  }

  .field-control {
    min-width: 0;

    :deep(.p-select),
    :deep(.p-multiselect),
    :deep(.p-datepicker),
    :deep(.p-inputtext) {
      width: 100%;
    }
  }

  .field-hint {
    color: var(--p-text-muted-color);
  }
}
</style>
