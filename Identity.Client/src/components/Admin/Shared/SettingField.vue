<script setup lang="ts">
/**
 * A field of an admin center settings form: the label, a "customised" tag when the value is
 * saved in the admin center (else it comes from appsettings), the input (default slot), and a
 * hint with the appsettings default.
 */
defineProps<{
  label: string
  /** The id of the input, for the label. */
  inputId?: string
  /** The value is saved in the admin center. */
  overridden?: boolean
  /** The appsettings value, shown as "Default: …". */
  defaultValue?: string | number | boolean | null
  hint?: string
}>()

defineSlots<{ default(): unknown }>()

const { t } = useTranslation('admin')

const display = (value: string | number | boolean | null | undefined) => {
  if (value === null || value === undefined || value === '') return t('setting.default-none')
  if (typeof value === 'boolean') return value ? t('setting.on') : t('setting.off')
  return String(value)
}
</script>

<template>
  <div class="setting-field">
    <div class="setting-label">
      <label :for="inputId">{{ label }}</label>
      <Tag
        v-if="overridden"
        :value="t('setting.overridden')"
        severity="info"
        class="setting-tag"
        v-tooltip.top="t('setting.overridden.tooltip')"
      />
    </div>
    <slot />
    <small v-if="hint" class="setting-hint">{{ hint }}</small>
    <small v-if="defaultValue !== undefined" class="setting-hint">
      {{ t('setting.default', { value: display(defaultValue) }) }}
    </small>
  </div>
</template>

<style lang="scss" scoped>
.setting-field {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  min-width: 0;

  :deep(.p-inputtext),
  :deep(.p-select),
  :deep(.p-inputnumber),
  :deep(.p-password) {
    width: 100%;
  }
}

.setting-label {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;

  label {
    font-weight: 600;
    font-size: 0.95rem;
  }
}

.setting-tag {
  font-size: 0.7rem;
  padding: 0.1rem 0.4rem;
}

.setting-hint {
  color: var(--p-text-muted-color);
  font-size: 0.82rem;
}
</style>
