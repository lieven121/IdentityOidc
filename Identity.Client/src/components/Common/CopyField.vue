<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import { useToast } from 'primevue'

const toast = useToast()
const { t } = useTranslation('common')

const props = withDefaults(
  defineProps<{
    inputId?: string
    label?: string
    value?: string
    extendedValue?: string
  }>(),
  {
    inputId: () => 'input-' + Math.random().toString(36).substring(7),
  },
)

const copyValue = computed(() => props.extendedValue || props.value)

const { isSupported, copy, copied } = useClipboard()
const copyToClipboard = (text?: string) => {
  if (isSupported.value && text) {
    copy(text)
  }
}

watch(copied, (newValue) => {
  if (newValue) {
    toast.add({
      severity: 'info',
      summary: t('copy.copied.summary'),
      detail: t('copy.copied.detail'),
      life: 3000,
      group: 'notifications',
    })
  }
})
</script>

<template>
  <LabelInput class="copy-field" :inputId="props.inputId" :label="props.label">
    <template #default>
      <div class="value-with-copy">
        <code>{{ props.value }}</code>
        <Button
          icon="fa-duotone fa-copy"
          text
          size="small"
          v-tooltip.top="t('copy.tooltip', { label })"
          :disabled="!isSupported || !copyValue"
          @click="() => copyToClipboard(copyValue)"
        />
      </div>
    </template>
  </LabelInput>
</template>

<style lang="scss" scoped>
.copy-field {
  --label-margin-bottom: 0rem;

  .value-with-copy {
    display: flex;
    align-items: center;
    gap: 0.5rem;

    code {
      flex: 1;
      background: var(--surface-100);
      padding: 0.5rem;
      border-radius: var(--border-radius);
      font-size: 0.85rem;
      font-family: monospace;
    }
  }
}
</style>
