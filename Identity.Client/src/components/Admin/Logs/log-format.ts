import { AuditCategory, LogLevel } from '@/resources/api-clients/identity-api-client'
import { currentLanguage } from '@/plugins/i18n'

/** Translation keys (namespace admin-logs) for the audit categories. */
export const categoryKeys: Record<AuditCategory, string> = {
  [AuditCategory.SignIn]: 'category.sign-in',
  [AuditCategory.Token]: 'category.token',
  [AuditCategory.Account]: 'category.account',
  [AuditCategory.Admin]: 'category.admin',
  [AuditCategory.Mail]: 'category.mail',
  [AuditCategory.Deactivation]: 'category.deactivation',
}

/** Translation keys (namespace admin-logs) for the log levels, None excluded. */
export const levelKeys: Partial<Record<LogLevel, string>> = {
  [LogLevel.Trace]: 'level.trace',
  [LogLevel.Debug]: 'level.debug',
  [LogLevel.Information]: 'level.information',
  [LogLevel.Warning]: 'level.warning',
  [LogLevel.Error]: 'level.error',
  [LogLevel.Critical]: 'level.critical',
}

export const levelSeverity = (level: LogLevel | undefined) =>
  level === undefined
    ? 'secondary'
    : level >= LogLevel.Error
      ? 'danger'
      : level === LogLevel.Warning
        ? 'warn'
        : level === LogLevel.Information
          ? 'info'
          : 'secondary'

/** "LoginFailed" -> "event.login-failed" (namespace admin-logs). */
export const eventKey = (eventName: string) =>
  `event.${eventName.replace(/(?<!^)(?=[A-Z])/g, '-').toLowerCase()}`

/** Date and time in the UI language, with seconds. */
export function formatDateTime(value: Date | string | undefined | null): string {
  if (!value) return ''
  const date = value instanceof Date ? value : new Date(value)
  return new Intl.DateTimeFormat(currentLanguage.value, {
    dateStyle: 'short',
    timeStyle: 'medium',
  }).format(date)
}
