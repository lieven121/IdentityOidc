<script setup lang="ts">
import { defaultLogoUrl, useBrandingStore } from '@/stores/branding'

/**
 * The company logo (branding). Falls back to the deployment's /images/logo.svg when no logo was
 * uploaded or it fails to load, and to the product name as text when that is missing too.
 */
const props = defineProps<{
  /** Show this image instead of the branding logo (e.g. a preview). */
  src?: string | null
}>()

const { t } = useTranslation('common')
const branding = useBrandingStore()

const failed = ref<string[]>([])
const source = computed(() =>
  [props.src, branding.logoUrl, defaultLogoUrl].find((url) => !!url && !failed.value.includes(url)),
)
watch(
  () => [props.src, branding.logoUrl],
  () => (failed.value = []),
)
const onError = () => {
  if (source.value) failed.value = [...failed.value, source.value]
}
</script>

<template>
  <img v-if="source" :src="source" :alt="t('logo')" @error="onError" />
  <span v-else class="brand-logo-text">{{ branding.productName }}</span>
</template>

<style lang="scss" scoped>
.brand-logo-text {
  font-size: 1.4rem;
  font-weight: 700;
  color: var(--p-primary-color);
  text-align: center;
}
</style>
