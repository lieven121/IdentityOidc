import 'vue-router'

export {}

declare module 'vue-router' {
  interface RouteMeta {
    /** Signed-in users only; others go to the login page (router/index.ts). */
    requiresAuth?: boolean
    /** Admins only; others go to their account page. */
    requiresAdmin?: boolean
    /** Page title (namespace:key), shown in the admin center breadcrumb. */
    titleKey?: string
    /** Admin center: the nav item to highlight on a page that isn't in the nav (e.g. a user's detail page). */
    navRoute?: string
  }
}
