import { useUserStore } from '@/stores/user'
import { createRouter, createWebHistory } from 'vue-router'
import { RouteNames } from './routes'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: RouteNames.Root,
      redirect: '/account',
    },
    {
      path: '/login',
      name: RouteNames.Login,
      component: () => import('../views/LoginView.vue'),
    },
    {
      path: '/logout',
      name: RouteNames.Logout,
      component: () => import('../views/LogoutView.vue'),
    },
    // Account recovery; the mailed links point here (Email/AccountMailer.cs).
    {
      path: '/forgot-password',
      name: RouteNames.ForgotPassword,
      component: () => import('../views/ForgotPasswordView.vue'),
    },
    {
      path: '/reset-password',
      name: RouteNames.ResetPassword,
      component: () => import('../views/ResetPasswordView.vue'),
      props: { mode: 'reset' },
    },
    {
      path: '/accept-invite',
      name: RouteNames.AcceptInvite,
      component: () => import('../views/ResetPasswordView.vue'),
      props: { mode: 'invite' },
    },
    {
      path: '/confirm-email',
      name: RouteNames.ConfirmEmail,
      component: () => import('../views/ConfirmEmailView.vue'),
    },
    {
      path: '/account',
      name: RouteNames.Account,
      component: () => import('../views/AccountView.vue'),
      meta: { requiresAuth: true },
      children: [
        {
          path: '',
          name: RouteNames.AccountDefault,
          redirect: '/account/info',
        },
        {
          path: 'info',
          name: RouteNames.AccountInfo,
          component: () => import('../components/Account/AccountInfo.vue'),
        },
        {
          path: 'security',
          name: RouteNames.Security,
          component: () => import('../components/Account/Security/SecuritySettings.vue'),
        },
        // Old admin URLs (before the admin center).
        {
          path: 'admin/:rest(.*)*',
          redirect: (to) => ({
            path: `/admin/${[to.params.rest].flat().join('/')}`,
            query: to.query,
          }),
        },
      ],
    },
    // Admin center: admins only (the guard below), nav in components/Admin/admin-nav.ts.
    {
      path: '/admin',
      name: RouteNames.Admin,
      component: () => import('../layouts/AdminLayout.vue'),
      meta: { requiresAuth: true, requiresAdmin: true },
      // Links to the admin center (by name) open the overview.
      redirect: { name: RouteNames.AdminOverview },
      children: [
        {
          path: '',
          name: RouteNames.AdminOverview,
          component: () => import('../components/Admin/Overview/Overview.vue'),
          meta: { titleKey: 'admin:nav.overview' },
        },
        {
          path: 'users',
          name: RouteNames.AdminUsers,
          component: () => import('../components/Admin/UsersManagement.vue'),
          meta: { titleKey: 'admin:nav.users' },
        },
        {
          path: 'users/:id',
          name: RouteNames.AdminUserDetail,
          component: () => import('../components/Admin/Users/UserDetail.vue'),
          props: true,
          meta: { titleKey: 'admin-users:detail.title', navRoute: RouteNames.AdminUsers },
        },
        {
          path: 'roles',
          name: RouteNames.AdminRoles,
          component: () => import('../components/Admin/RolesManagement.vue'),
          meta: { titleKey: 'admin:nav.roles' },
        },
        {
          path: 'applications',
          name: RouteNames.AdminApplications,
          component: () => import('../components/Admin/ApplicationsManagement.vue'),
          meta: { titleKey: 'admin:nav.applications' },
        },
        {
          path: 'logs/sign-ins',
          name: RouteNames.AdminSignInLogs,
          component: () => import('../components/Admin/Logs/SignInLogs.vue'),
          meta: { titleKey: 'admin:nav.sign-in-logs' },
        },
        {
          path: 'logs/audit',
          name: RouteNames.AdminAuditLogs,
          component: () => import('../components/Admin/Logs/AuditLogs.vue'),
          meta: { titleKey: 'admin:nav.audit-logs' },
        },
        {
          path: 'logs/app',
          name: RouteNames.AdminAppLogs,
          component: () => import('../components/Admin/Logs/AppLogs.vue'),
          meta: { titleKey: 'admin:nav.app-logs' },
        },
        {
          path: 'security-policies',
          name: RouteNames.AdminSecurityPolicies,
          component: () => import('../components/Admin/Settings/SecurityPolicies.vue'),
          meta: { titleKey: 'admin:nav.security-policies' },
        },
        {
          path: 'settings/mail',
          name: RouteNames.AdminMail,
          component: () => import('../components/Admin/Settings/MailSettings.vue'),
          meta: { titleKey: 'admin:nav.mail' },
        },
        {
          path: 'settings/branding',
          name: RouteNames.AdminBranding,
          component: () => import('../components/Admin/Settings/Branding.vue'),
          meta: { titleKey: 'admin:nav.branding' },
        },
      ],
    },
    // Sign-in to an application refused (OpenIdConnectEndpoints.cs redirects here).
    {
      path: '/access-denied',
      name: RouteNames.AccessDenied,
      component: () => import('../views/AccessDeniedView.vue'),
    },
    {
      path: '/error',
      name: RouteNames.Error,
      component: () => import('../views/ErrorView.vue'),
    },
    {
      path: '/:pathMatch(.*)*',
      name: RouteNames.NotFound,
      component: () => import('../views/ErrorView.vue'),
    },
  ],
})

router.beforeEach(async (to, from, next) => {
  if (window.location.hostname === 'localhost' && window.location.port === '5173') {
    window.location.href = 'https://localhost:7038' + to.fullPath
    return
  }
  const userStore = useUserStore()
  await userStore.loadUser()
  // Users who must use 2FA can only reach the security page until it is set up.
  const exempt: (string | symbol | undefined | null)[] = [
    RouteNames.Security,
    RouteNames.Logout,
    RouteNames.Login,
    RouteNames.ForgotPassword,
    RouteNames.ResetPassword,
    RouteNames.AcceptInvite,
    RouteNames.ConfirmEmail,
    RouteNames.AccessDenied,
    RouteNames.Error,
    RouteNames.NotFound,
  ]
  // meta is merged from parent to child, so children of /account and /admin inherit these.
  if (to.meta.requiresAuth && !userStore.isAuthenticated) {
    next('/login?ReturnUrl=' + encodeURIComponent(to.fullPath))
  } else if (userStore.user?.requiresTwoFactorSetup && !exempt.includes(to.name)) {
    next({
      name: RouteNames.Security,
      query: {
        setup: 'required',
        ...(to.query.ReturnUrl ? { ReturnUrl: to.query.ReturnUrl } : {}),
      },
    })
  } else if (to.meta.requiresAdmin && !userStore.isAdmin) {
    next({ name: RouteNames.AccountInfo })
  } else {
    next()
  }
})

export default router
