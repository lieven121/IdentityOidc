<script setup lang="ts">
/**
 * The frame of an admin center page: title, optional description and actions (top right), then
 * the content on a card. Use `flush` for content that brings its own padding (a DataTable).
 */
defineProps<{
  title: string
  description?: string
  /** A Font Awesome class, e.g. "fa-duotone fa-users". */
  icon?: string
  /** No padding around the content. */
  flush?: boolean
  /** No card around the content: for pages made of their own cards (settings). */
  bare?: boolean
}>()

defineSlots<{
  default(): unknown
  actions?(): unknown
  /** Between the header and the card, e.g. tabs or a FilterBar. */
  toolbar?(): unknown
}>()
</script>

<template>
  <section class="admin-page">
    <header class="admin-page-header">
      <div class="admin-page-titles">
        <h1>
          <i v-if="icon" :class="icon" aria-hidden="true"></i>
          <span>{{ title }}</span>
        </h1>
        <p v-if="description" class="admin-page-description">{{ description }}</p>
      </div>
      <div v-if="$slots.actions" class="admin-page-actions">
        <slot name="actions" />
      </div>
    </header>
    <slot name="toolbar" />
    <div v-if="bare" class="admin-page-bare">
      <slot />
    </div>
    <div v-else class="admin-page-body" :class="{ flush }">
      <slot />
    </div>
  </section>
</template>

<style lang="scss" scoped>
.admin-page {
  display: flex;
  flex-direction: column;
  gap: 1rem;
  min-width: 0;
}

.admin-page-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 1rem;
  flex-wrap: wrap;
}

.admin-page-titles {
  min-width: 0;

  h1 {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    margin: 0;
    font-size: 1.6rem;
    font-weight: 600;

    i {
      color: var(--accent-color, var(--p-primary-color));
      font-size: 1.4rem;
    }
  }
}

.admin-page-description {
  margin: 0.35rem 0 0;
  color: var(--p-text-muted-color);
  font-size: 0.9rem;
  max-width: 60rem;
}

.admin-page-actions {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.admin-page-bare {
  min-width: 0;
}

.admin-page-body {
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-content-border-radius, 6px);
  padding: 1.25rem;
  min-width: 0;

  &.flush {
    padding: 0;
    overflow: hidden;
  }
}

@media (max-width: 640px) {
  .admin-page-titles h1 {
    font-size: 1.3rem;
  }

  .admin-page-actions {
    width: 100%;

    :deep(.p-button) {
      flex: 1;
    }
  }

  .admin-page-body {
    padding: 0.85rem;
  }
}
</style>
