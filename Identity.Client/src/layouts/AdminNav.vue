<script setup lang="ts">
import { adminNav } from '@/components/Admin/admin-nav'

/** The admin center nav: groups that collapse (remembered in this browser) with their links. */
const props = defineProps<{ activeRouteName: string | null }>()
const emit = defineEmits<{ navigate: [] }>()

const { t } = useTranslation('admin')

const groups = computed(() => adminNav.filter((group) => group.items.length > 0))
const collapsed = useLocalStorage<string[]>('admin-nav-collapsed', [])

const isOpen = (id: string) => !collapsed.value.includes(id)
const toggle = (id: string) => {
  collapsed.value = isOpen(id) ? [...collapsed.value, id] : collapsed.value.filter((g) => g !== id)
}
const isActive = (routeName: string) => props.activeRouteName === routeName
</script>

<template>
  <nav class="admin-nav" :aria-label="t('nav.label')">
    <template v-for="group in groups" :key="group.id">
      <div v-if="group.labelKey" class="nav-group">
        <button
          type="button"
          class="nav-group-header"
          :aria-expanded="isOpen(group.id)"
          :aria-controls="`admin-nav-${group.id}`"
          @click="toggle(group.id)"
        >
          <i v-if="group.icon" :class="group.icon" aria-hidden="true"></i>
          <span>{{ t(group.labelKey) }}</span>
          <i
            class="fa-duotone fa-chevron-down chevron"
            :class="{ closed: !isOpen(group.id) }"
            aria-hidden="true"
          ></i>
        </button>
        <ul v-show="isOpen(group.id)" :id="`admin-nav-${group.id}`" class="nav-items nested">
          <li v-for="item in group.items" :key="item.routeName">
            <router-link
              :to="{ name: item.routeName }"
              class="nav-link"
              :class="{ active: isActive(item.routeName) }"
              :aria-current="isActive(item.routeName) ? 'page' : undefined"
              @click="emit('navigate')"
            >
              <i :class="item.icon" aria-hidden="true"></i>
              <span>{{ t(item.labelKey) }}</span>
            </router-link>
          </li>
        </ul>
      </div>
      <ul v-else class="nav-items">
        <li v-for="item in group.items" :key="item.routeName">
          <router-link
            :to="{ name: item.routeName }"
            class="nav-link top-level"
            :class="{ active: isActive(item.routeName) }"
            :aria-current="isActive(item.routeName) ? 'page' : undefined"
            @click="emit('navigate')"
          >
            <i :class="item.icon" aria-hidden="true"></i>
            <span>{{ t(item.labelKey) }}</span>
          </router-link>
        </li>
      </ul>
    </template>
  </nav>
</template>

<style lang="scss" scoped>
.admin-nav {
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
  padding: 0.5rem;
}

.nav-items {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.1rem;

  &.nested .nav-link {
    padding-left: 2.35rem;
  }
}

.nav-group-header,
.nav-link {
  display: flex;
  align-items: center;
  gap: 0.65rem;
  width: 100%;
  padding: 0.5rem 0.75rem;
  border: 0;
  border-radius: 4px;
  background: transparent;
  color: var(--p-text-color);
  font: inherit;
  font-size: 0.92rem;
  text-align: left;
  text-decoration: none;
  cursor: pointer;

  &:hover {
    background: var(--p-content-hover-background, var(--p-surface-100));
  }

  &:focus-visible {
    outline: 2px solid var(--p-primary-color);
    outline-offset: -2px;
  }

  i {
    width: 1.1rem;
    text-align: center;
    color: var(--accent-color, var(--p-primary-color));
  }
}

.nav-group-header {
  font-weight: 600;

  .chevron {
    margin-left: auto;
    font-size: 0.75rem;
    color: var(--p-text-muted-color);
    transition: transform 0.15s;

    &.closed {
      transform: rotate(-90deg);
    }
  }
}

.nav-link.top-level {
  font-weight: 600;
}

.nav-link.active {
  position: relative;
  background: var(--p-highlight-background);
  color: var(--p-highlight-color);
  font-weight: 600;

  &::before {
    content: '';
    position: absolute;
    left: 0;
    top: 0.35rem;
    bottom: 0.35rem;
    width: 3px;
    border-radius: 2px;
    background: var(--accent-color, var(--p-primary-color));
  }
}
</style>
