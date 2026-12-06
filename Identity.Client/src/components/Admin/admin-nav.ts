import { RouteNames, type RouteName } from '@/router/routes'

/** A link in the admin center's left nav. Labels are keys in the "admin" namespace. */
export interface AdminNavItem {
  routeName: RouteName
  labelKey: string
  /** A Font Awesome class. */
  icon: string
}

/** A nav group. Without a label its items are shown at the top level. Empty groups are hidden. */
export interface AdminNavGroup {
  id: string
  labelKey?: string
  icon?: string
  items: AdminNavItem[]
}

/**
 * The admin center nav (layouts/AdminLayout.vue). To add a page: add its route under /admin in
 * router/index.ts (with meta.titleKey), then an item here with a "nav.*" label in
 * Translations/{lang}/admin.json.
 */
export const adminNav: AdminNavGroup[] = [
  {
    id: 'overview',
    items: [
      {
        routeName: RouteNames.AdminOverview,
        labelKey: 'nav.overview',
        icon: 'fa-duotone fa-gauge',
      },
    ],
  },
  {
    id: 'identity',
    labelKey: 'nav.group.identity',
    icon: 'fa-duotone fa-id-card',
    items: [
      { routeName: RouteNames.AdminUsers, labelKey: 'nav.users', icon: 'fa-duotone fa-users' },
      { routeName: RouteNames.AdminRoles, labelKey: 'nav.roles', icon: 'fa-duotone fa-key' },
    ],
  },
  {
    id: 'applications',
    items: [
      {
        routeName: RouteNames.AdminApplications,
        labelKey: 'nav.applications',
        icon: 'fa-duotone fa-box',
      },
    ],
  },
  {
    id: 'protection',
    labelKey: 'nav.group.protection',
    icon: 'fa-duotone fa-shield-halved',
    items: [
      {
        routeName: RouteNames.AdminSecurityPolicies,
        labelKey: 'nav.security-policies',
        icon: 'fa-duotone fa-shield-check',
      },
    ],
  },
  {
    id: 'monitoring',
    labelKey: 'nav.group.monitoring',
    icon: 'fa-duotone fa-chart-line',
    items: [
      {
        routeName: RouteNames.AdminSignInLogs,
        labelKey: 'nav.sign-in-logs',
        icon: 'fa-duotone fa-right-to-bracket',
      },
      {
        routeName: RouteNames.AdminAuditLogs,
        labelKey: 'nav.audit-logs',
        icon: 'fa-duotone fa-clipboard-list',
      },
      {
        routeName: RouteNames.AdminAppLogs,
        labelKey: 'nav.app-logs',
        icon: 'fa-duotone fa-file-lines',
      },
    ],
  },
  {
    id: 'settings',
    labelKey: 'nav.group.settings',
    icon: 'fa-duotone fa-gear',
    items: [
      { routeName: RouteNames.AdminMail, labelKey: 'nav.mail', icon: 'fa-duotone fa-envelope' },
      {
        routeName: RouteNames.AdminBranding,
        labelKey: 'nav.branding',
        icon: 'fa-duotone fa-palette',
      },
    ],
  },
]

/** The group and item for a route name, for the breadcrumb and the active state. */
export function findAdminNavItem(routeName: string | null | undefined) {
  for (const group of adminNav) {
    const item = group.items.find((i) => i.routeName === routeName)
    if (item) return { group, item }
  }
  return null
}
