export const RouteNames = {
  Root: 'Root',
  Login: 'Login',
  Logout: 'Logout',
  ForgotPassword: 'ForgotPassword',
  ResetPassword: 'ResetPassword',
  AcceptInvite: 'AcceptInvite',
  ConfirmEmail: 'ConfirmEmail',
  AccessDenied: 'AccessDenied',
  Error: 'Error',
  NotFound: 'NotFound',
  Account: 'Account',
  AccountDefault: 'AccountDefault',
  AccountInfo: 'AccountInfo',
  Security: 'Security',
  // Admin center (/admin, layouts/AdminLayout.vue; nav in components/Admin/admin-nav.ts)
  Admin: 'Admin',
  AdminUsers: 'AdminUsers',
  AdminRoles: 'AdminRoles',
  AdminApplications: 'AdminApplications',
  AdminSignInLogs: 'AdminSignInLogs',
  AdminAuditLogs: 'AdminAuditLogs',
  AdminAppLogs: 'AdminAppLogs',
  AdminSecurityPolicies: 'AdminSecurityPolicies',
  AdminMail: 'AdminMail',
  AdminBranding: 'AdminBranding',
} as const

export type RouteName = (typeof RouteNames)[keyof typeof RouteNames]
