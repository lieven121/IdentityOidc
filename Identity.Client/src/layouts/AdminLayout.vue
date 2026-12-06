<script setup lang="ts">
import type { MenuItem } from 'primevue/menuitem'
import type Menu from 'primevue/menu'
import { findAdminNavItem } from '@/components/Admin/admin-nav'
import { RouteNames } from '@/router/routes'
import AdminNav from './AdminNav.vue'

/**
 * The admin center (/admin): header with breadcrumb and user menu, the nav on the left (a drawer
 * on small screens), and the page. Pages use components/Admin/Shared/AdminPage.vue.
 */
const { t } = useTranslation('admin')
const route = useRoute()
const router = useRouter()
const userStore = useUserStore()
const breadcrumbTail = useAdminBreadcrumb()

const isMobile = useMediaQuery('(max-width: 960px)')
const drawerOpen = ref(false)

// A page that isn't in the nav (a detail page) highlights its parent (meta.navRoute).
const activeRouteName = computed(() => (route.meta.navRoute ?? route.name ?? null) as string | null)
const activeNav = computed(() => findAdminNavItem(activeRouteName.value))

const pageTitle = computed(() => (route.meta.titleKey ? t(route.meta.titleKey) : null))

interface Crumb {
  label: string
  to?: { name: string }
}

const breadcrumb = computed<Crumb[]>(() => {
  const crumbs: Crumb[] = [{ label: t('title'), to: { name: RouteNames.Admin } }]
  const nav = activeNav.value
  if (nav?.group.labelKey) crumbs.push({ label: t(nav.group.labelKey) })
  if (nav) crumbs.push({ label: t(nav.item.labelKey), to: { name: nav.item.routeName } })
  else if (pageTitle.value) crumbs.push({ label: pageTitle.value })
  if (breadcrumbTail.value) crumbs.push({ label: breadcrumbTail.value })
  else if (nav && route.name !== nav.item.routeName && pageTitle.value)
    crumbs.push({ label: pageTitle.value })
  // The last crumb is the current page, not a link.
  const last = crumbs[crumbs.length - 1]
  if (last) last.to = undefined
  return crumbs
})

useTitle(() => [breadcrumbTail.value ?? pageTitle.value, t('title')].filter(Boolean).join(' · '))

watch(
  () => route.name,
  () => {
    breadcrumbTail.value = null
    drawerOpen.value = false
  },
)
watch(isMobile, (mobile) => {
  if (!mobile) drawerOpen.value = false
})

// User menu
const userMenu = ref<InstanceType<typeof Menu> | null>(null)
const userMenuItems = computed<MenuItem[]>(() => [
  {
    label: t('user-menu.my-account'),
    icon: 'fa-duotone fa-user',
    command: () => router.push({ name: RouteNames.AccountInfo }),
  },
  {
    label: t('user-menu.security'),
    icon: 'fa-duotone fa-shield',
    command: () => router.push({ name: RouteNames.Security }),
  },
  { separator: true },
  {
    label: t('user-menu.sign-out'),
    icon: 'fa-duotone fa-right-from-bracket',
    command: () => userStore.logout(),
  },
])
const initial = computed(() => userStore.user?.username?.[0]?.toUpperCase() ?? '?')
</script>

<template>
  <div class="admin-layout" :class="{ mobile: isMobile }">
    <header class="admin-header">
      <Button
        v-if="isMobile"
        icon="fa-duotone fa-bars"
        text
        severity="secondary"
        :aria-label="t('nav.open')"
        :aria-expanded="drawerOpen"
        @click="drawerOpen = true"
      />
      <router-link :to="{ name: RouteNames.Admin }" class="brand">
        <img src="/images/logo.svg" :alt="t('common:logo')" class="brand-logo" />
        <span class="brand-title">{{ t('title') }}</span>
      </router-link>

      <div class="header-end">
        <Button
          as="router-link"
          :to="{ name: RouteNames.AccountInfo }"
          :label="isMobile ? undefined : t('my-account')"
          :aria-label="t('my-account')"
          icon="fa-duotone fa-house-user"
          text
          severity="secondary"
        />
        <LanguageSwitcher v-if="!isMobile" />
        <button
          type="button"
          class="user-button"
          :aria-label="t('user-menu.open')"
          aria-haspopup="true"
          aria-controls="admin-user-menu"
          @click="userMenu?.toggle($event)"
        >
          <Avatar :label="initial" shape="circle" class="user-avatar" />
          <span v-if="!isMobile" class="user-name">{{ userStore.user?.username }}</span>
        </button>
        <Menu id="admin-user-menu" ref="userMenu" :model="userMenuItems" popup>
          <template #start>
            <div class="user-menu-header">
              <strong>{{ userStore.user?.username }}</strong>
              <small>{{ userStore.user?.email }}</small>
              <LanguageSwitcher v-if="isMobile" />
            </div>
          </template>
        </Menu>
      </div>
    </header>

    <div class="admin-body">
      <aside v-if="!isMobile" class="admin-sidebar">
        <AdminNav :active-route-name="activeRouteName" />
      </aside>
      <Drawer v-else v-model:visible="drawerOpen" :header="t('title')" class="admin-nav-drawer">
        <AdminNav :active-route-name="activeRouteName" @navigate="drawerOpen = false" />
      </Drawer>

      <main class="admin-main">
        <nav class="breadcrumb" :aria-label="t('breadcrumb')">
          <ol>
            <li v-for="(crumb, index) in breadcrumb" :key="index">
              <router-link v-if="crumb.to" :to="crumb.to">{{ crumb.label }}</router-link>
              <span v-else :aria-current="index === breadcrumb.length - 1 ? 'page' : undefined">
                {{ crumb.label }}
              </span>
            </li>
          </ol>
        </nav>
        <router-view />
      </main>
    </div>
  </div>
</template>

<style lang="scss" scoped>
$header-height: 3.25rem;

.admin-layout {
  display: flex;
  flex-direction: column;
  height: 100dvh;
  background: var(--p-surface-100);
  color: var(--p-text-color);
}

.admin-header {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  height: $header-height;
  flex-shrink: 0;
  padding: 0 0.75rem 0 1rem;
  background: var(--p-content-background);
  border-bottom: 1px solid var(--p-content-border-color);
  z-index: 2;
}

.brand {
  display: flex;
  align-items: center;
  gap: 0.6rem;
  color: inherit;
  text-decoration: none;
  min-width: 0;

  .brand-logo {
    height: 1.75rem;
  }

  .brand-title {
    font-weight: 600;
    font-size: 1.05rem;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
}

.header-end {
  display: flex;
  align-items: center;
  gap: 0.35rem;
  margin-left: auto;
}

.user-button {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.25rem 0.5rem;
  border: 0;
  border-radius: 999px;
  background: transparent;
  color: inherit;
  font: inherit;
  cursor: pointer;

  &:hover {
    background: var(--p-content-hover-background, var(--p-surface-100));
  }

  &:focus-visible {
    outline: 2px solid var(--p-primary-color);
  }

  .user-avatar {
    background: var(--accent-color, var(--p-primary-color));
    color: var(--accent-inverse-color, #fff);
  }

  .user-name {
    font-size: 0.9rem;
    max-width: 12rem;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
}

.user-menu-header {
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
  padding: 0.6rem 0.9rem 0.4rem;

  small {
    color: var(--p-text-muted-color);
  }

  .language-switcher {
    margin-top: 0.4rem;
  }
}

.admin-body {
  display: flex;
  flex: 1;
  min-height: 0;
}

.admin-sidebar {
  width: 16rem;
  flex-shrink: 0;
  overflow-y: auto;
  background: var(--p-content-background);
  border-right: 1px solid var(--p-content-border-color);
}

.admin-main {
  flex: 1;
  min-width: 0;
  overflow-y: auto;
  padding: 1rem 1.5rem 2rem;
}

.breadcrumb {
  margin-bottom: 0.75rem;
  font-size: 0.85rem;

  ol {
    display: flex;
    flex-wrap: wrap;
    gap: 0.35rem;
    list-style: none;
    margin: 0;
    padding: 0;
  }

  li {
    display: flex;
    align-items: center;
    gap: 0.35rem;
    color: var(--p-text-muted-color);

    & + li::before {
      content: '›';
    }
  }

  a {
    color: var(--p-primary-color);
    text-decoration: none;

    &:hover {
      text-decoration: underline;
    }
  }
}

.mobile .admin-main {
  padding: 0.75rem 0.75rem 1.5rem;
}
</style>
