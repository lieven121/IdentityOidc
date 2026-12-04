<script setup lang="ts">
// Centered card on the login background, shared by the forgot/reset password, invite and
// confirm email pages.
defineProps<{
  title: string
  icon?: string
}>()

// The branding images are supplied at deploy time, so the build must not resolve them.
const logo = '/images/logo.svg'
const { t } = useTranslation('common')
</script>

<template>
  <div class="recovery-view">
    <div class="recovery-background"></div>
    <div class="recovery-wrapper">
      <Card class="recovery-card">
        <template #content>
          <div class="language-row"><LanguageSwitcher /></div>
          <div class="logo-wrapper"><img class="logo" :src="logo" :alt="t('logo')" /></div>
          <i v-if="icon" class="recovery-icon" :class="icon" aria-hidden="true"></i>
          <h2>{{ title }}</h2>
          <slot />
        </template>
      </Card>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.recovery-view {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  height: 100%;
  min-height: 0;

  .recovery-background,
  .recovery-wrapper {
    grid-row: 1;
    grid-column: 1;
  }

  .recovery-background {
    background-image: url('/images/bg.jpg');
    background-repeat: no-repeat;
    background-size: cover;
    background-position: right;
    background-position-x: 80%;
  }

  .recovery-wrapper {
    padding: 1rem;
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    grid-template-rows: 15dvh auto 1fr;
    place-items: center;

    @media (max-width: 1200px) {
      grid-template-rows: 10dvh auto 1fr;
    }
  }
}

.recovery-card {
  width: 100%;
  grid-row: 2;
  max-width: 30rem;

  :deep(.p-card-body) {
    display: flex;
    flex-direction: column;
    align-items: center;
  }

  .language-row {
    width: 100%;
    display: flex;
    justify-content: flex-end;
  }

  .logo-wrapper {
    display: flex;

    .logo {
      max-width: 80%;
      margin: 1rem auto;
    }
  }

  .recovery-icon {
    font-size: 2.5rem;
    color: var(--p-primary-color);
  }

  h2 {
    margin: 0.75rem 0 1rem;
    text-align: center;
  }

  :deep(.recovery-text) {
    margin: 0 0 1rem;
    color: var(--p-text-muted-color);
    text-align: center;
  }

  :deep(.recovery-form) {
    width: 100%;
    display: flex;
    flex-direction: column;
    gap: 1rem;

    .field {
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
    }

    .p-password,
    .p-inputtext {
      width: 100%;
    }
  }

  :deep(.recovery-buttons) {
    width: 100%;
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    margin-top: 1rem;
  }

  :deep(.p-message) {
    width: 100%;
    margin-bottom: 1rem;
  }
}
</style>
