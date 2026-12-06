<script setup lang="ts">
/**
 * A titled group of settings fields (SettingField) in a responsive two-column grid. Put a field
 * that needs the full width in an element with the class "span-all".
 */
defineProps<{
  title: string
  description?: string
  /** A Font Awesome class. */
  icon?: string
}>()

defineSlots<{
  default(): unknown
  /** Next to the title, e.g. a status tag. */
  aside?(): unknown
}>()
</script>

<template>
  <section class="settings-card">
    <header class="settings-card-header">
      <h2>
        <i v-if="icon" :class="icon" aria-hidden="true"></i>
        <span>{{ title }}</span>
      </h2>
      <slot name="aside" />
    </header>
    <p v-if="description" class="settings-card-description">{{ description }}</p>
    <div class="settings-card-grid">
      <slot />
    </div>
  </section>
</template>

<style lang="scss" scoped>
.settings-card {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-content-border-radius, 6px);
  padding: 1.25rem;
  min-width: 0;
}

.settings-card-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  flex-wrap: wrap;

  h2 {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    margin: 0;
    font-size: 1.1rem;
    font-weight: 600;

    i {
      color: var(--accent-color, var(--p-primary-color));
    }
  }
}

.settings-card-description {
  margin: 0;
  color: var(--p-text-muted-color);
  font-size: 0.88rem;
}

.settings-card-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1.1rem 1.5rem;

  :slotted(.span-all) {
    grid-column: 1 / -1;
  }
}

@media (max-width: 720px) {
  .settings-card {
    padding: 0.9rem;
  }

  .settings-card-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
