<script setup lang="ts">
import { languages } from 'virtual:translations'
import { currentLanguage } from '@/plugins/i18n'

const { t } = useTranslation('common')
const userStore = useUserStore()

// Each language is named in its own language (common:language.{code}).
const options = computed(() =>
  languages.map((value) => ({ value, label: t(`language.${value.toLowerCase()}`) })),
)

const language = computed({
  get: () => currentLanguage.value,
  set: (value: string) => void userStore.changeLanguage(value),
})
</script>

<template>
  <Select
    v-model="language"
    class="language-switcher"
    :options="options"
    option-label="label"
    option-value="value"
    :aria-label="t('language')"
    size="small"
  >
    <template #value="{ value }">
      <span class="language-value">
        <i class="fa-duotone fa-language" aria-hidden="true"></i>
        {{ options.find((o) => o.value === value)?.label }}
      </span>
    </template>
  </Select>
</template>

<style lang="scss" scoped>
.language-value {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
}
</style>
