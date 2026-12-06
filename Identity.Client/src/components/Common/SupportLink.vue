<script setup lang="ts">
import { useBrandingStore } from '@/stores/branding'

/** "Need help?" link to the support address of the branding; nothing when none is set. */
const { t } = useTranslation('common')
const branding = useBrandingStore()
</script>

<template>
  <a
    v-if="branding.supportUrl"
    class="support-link"
    :href="branding.supportUrl"
    target="_blank"
    rel="noopener noreferrer"
  >
    <i class="fa-duotone fa-life-ring" aria-hidden="true"></i>
    <span>{{ t('support.link') }}</span>
  </a>
</template>

<style lang="scss" scoped>
.support-link {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  margin-top: 1rem;
  font-size: 0.88rem;
  color: var(--p-primary-color);
  text-decoration: none;

  &:hover {
    text-decoration: underline;
  }
}
</style>
