/**
 * The last breadcrumb segment of the admin center, for pages whose title is data (a user's
 * email on the user detail page). AdminLayout clears it on every navigation:
 * `useAdminBreadcrumb().value = user.email`.
 */
const current = ref<string | null>(null)

export function useAdminBreadcrumb() {
  return current
}
