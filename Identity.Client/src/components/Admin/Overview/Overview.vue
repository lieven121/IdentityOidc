<script setup lang="ts">
import { AdminClient, AdminOverviewDto } from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'
import { eventKey, formatDateTime } from '@/components/Admin/Logs/log-format'
import SignInChart from './SignInChart.vue'

/**
 * Admin center dashboard (/admin): warnings, user tiles that link to the filtered users list,
 * sign-ins of the last 7 days, failing IP addresses, certificates, mail and recent admin activity.
 */
const { t } = useTranslation('admin-overview')
const adminClient = new AdminClient()

const overview = ref<AdminOverviewDto | null>(null)
const isLoading = ref(true)
const loadFailed = ref(false)

const load = async () => {
  isLoading.value = true
  loadFailed.value = false
  try {
    overview.value = await adminClient.admin_GetOverview()
  } catch (error) {
    console.error('Failed to load the overview:', error)
    loadFailed.value = true
  } finally {
    isLoading.value = false
  }
}
onMounted(load)

const users = computed(() => overview.value?.users)
const usersLink = (query: Record<string, string> = {}) => ({ name: RouteNames.AdminUsers, query })

const tiles = computed(() => [
  {
    label: t('tile.total'),
    value: users.value?.total,
    icon: 'fa-duotone fa-users',
    to: usersLink(),
  },
  {
    label: t('tile.active'),
    value: users.value?.active,
    icon: 'fa-duotone fa-user-check',
    severity: 'success' as const,
    to: usersLink({ status: 'active' }),
  },
  {
    label: t('tile.deactivated'),
    value: users.value?.deactivated,
    icon: 'fa-duotone fa-user-slash',
    severity: 'secondary' as const,
    to: usersLink({ status: 'deactivated' }),
  },
  {
    label: t('tile.locked'),
    value: users.value?.locked,
    icon: 'fa-duotone fa-user-lock',
    severity: users.value?.locked ? ('warn' as const) : ('secondary' as const),
    to: usersLink({ status: 'locked' }),
  },
  {
    label: t('tile.without-mfa'),
    value: users.value?.withoutMfa,
    icon: 'fa-duotone fa-shield-xmark',
    severity: users.value?.withoutMfa ? ('warn' as const) : ('secondary' as const),
    to: usersLink({ status: 'no-mfa' }),
  },
  {
    label: t('tile.unconfirmed'),
    value: users.value?.unconfirmed,
    icon: 'fa-duotone fa-envelope-circle-check',
    severity: 'info' as const,
    to: usersLink({ status: 'unconfirmed' }),
  },
  {
    label: t('tile.pending-invites'),
    value: users.value?.pendingInvites,
    icon: 'fa-duotone fa-paper-plane',
    severity: 'info' as const,
    to: usersLink({ status: 'pending-invite' }),
  },
  {
    label: t('tile.applications'),
    value: overview.value?.applications,
    icon: 'fa-duotone fa-box',
    to: { name: RouteNames.AdminApplications },
  },
])

const totals = computed(() => {
  const days = overview.value?.signIns ?? []
  return {
    succeeded: days.reduce((sum, d) => sum + (d.succeeded ?? 0), 0),
    failed: days.reduce((sum, d) => sum + (d.failed ?? 0), 0),
  }
})

const daysUntil = (date: Date | undefined) =>
  date ? Math.floor((new Date(date).getTime() - Date.now()) / 86_400_000) : null

interface Warning {
  key: string
  severity: 'warn' | 'error'
  text: string
  to?: object
  action?: string
}

const warnings = computed<Warning[]>(() => {
  const o = overview.value
  if (!o) return []
  const list: Warning[] = []
  for (const cert of o.certificates ?? []) {
    const days = daysUntil(cert.notAfter)
    if (days === null || days >= 30) continue
    list.push({
      key: `cert-${cert.usage}-${cert.thumbprint}`,
      severity: days < 7 ? 'error' : 'warn',
      text:
        days < 0
          ? t(
              `warning.certificate-expired.${cert.usage === 'encryption' ? 'encryption' : 'signing'}`,
              {
                date: formatDateTime(cert.notAfter),
              },
            )
          : t(
              `warning.certificate-expires.${cert.usage === 'encryption' ? 'encryption' : 'signing'}`,
              {
                count: days,
                date: formatDateTime(cert.notAfter),
              },
            ),
    })
  }
  if (!o.mail.smtpConfigured)
    list.push({
      key: 'mail',
      severity: 'warn',
      text: t('warning.mail-not-configured'),
      to: { name: RouteNames.AdminMail },
      action: t('warning.configure'),
    })
  else if (o.mail.lastAttemptFailed)
    list.push({
      key: 'mail-failed',
      severity: 'error',
      text: t('warning.mail-failed', { date: formatDateTime(o.mail.lastFailedAt) }),
      to: { name: RouteNames.AdminMail },
      action: t('warning.view'),
    })
  if (o.users.adminsWithoutMfa)
    list.push({
      key: 'admins-mfa',
      severity: 'warn',
      text: t('warning.admins-without-mfa', { count: o.users.adminsWithoutMfa }),
      to: usersLink({ role: 'Admin', status: 'no-mfa' }),
      action: t('warning.view-users'),
    })
  return list
})

const certificateState = (notAfter: Date | undefined) => {
  const days = daysUntil(notAfter)
  if (days === null) return { value: t('certificates.no-expiry'), severity: 'secondary' }
  if (days < 0) return { value: t('certificates.expired'), severity: 'danger' }
  if (days < 30) return { value: t('certificates.expires-in', { count: days }), severity: 'warn' }
  return { value: t('certificates.valid'), severity: 'success' }
}

const eventLabel = (name: string | undefined) =>
  name ? t(`admin-logs:${eventKey(name)}`, { defaultValue: name }) : ''
</script>

<template>
  <AdminPage :title="t('title')" :description="t('description')" icon="fa-duotone fa-gauge" bare>
    <template #actions>
      <Button
        :label="t('admin:action.refresh')"
        icon="fa-duotone fa-arrows-rotate"
        severity="secondary"
        outlined
        :loading="isLoading"
        @click="load"
      />
    </template>

    <Message v-if="loadFailed" severity="error" :closable="false">{{ t('load-failed') }}</Message>

    <div class="overview">
      <div v-if="warnings.length" class="warnings">
        <Message
          v-for="warning in warnings"
          :key="warning.key"
          :severity="warning.severity"
          :closable="false"
          icon="fa-duotone fa-triangle-exclamation"
        >
          <span class="warning-text">{{ warning.text }}</span>
          <RouterLink v-if="warning.to" :to="warning.to" class="warning-link">{{
            warning.action
          }}</RouterLink>
        </Message>
      </div>

      <section :aria-label="t('section.users')" class="tiles">
        <StatTile
          v-for="tile in tiles"
          :key="tile.label"
          :label="tile.label"
          :value="tile.value"
          :icon="tile.icon"
          :severity="tile.severity"
          :to="tile.to"
          :loading="isLoading && !overview"
        />
      </section>

      <div class="cards">
        <section class="card wide">
          <header>
            <h2>{{ t('section.sign-ins') }}</h2>
            <RouterLink :to="{ name: RouteNames.AdminSignInLogs }">{{
              t('link.sign-in-logs')
            }}</RouterLink>
          </header>
          <p class="muted">
            {{ t('sign-ins.summary', { succeeded: totals.succeeded, failed: totals.failed }) }}
          </p>
          <Skeleton v-if="!overview" height="12rem" />
          <SignInChart v-else :days="overview.signIns ?? []" />
        </section>

        <section class="card">
          <header>
            <h2>{{ t('section.failing-ips') }}</h2>
          </header>
          <ul v-if="overview?.topFailingIps?.length" class="list">
            <li v-for="ip in overview.topFailingIps" :key="ip.ipAddress">
              <div class="list-main">
                <code>{{ ip.ipAddress }}</code>
                <small class="muted">{{
                  t('failing-ips.last', { date: formatDateTime(ip.lastAt) })
                }}</small>
              </div>
              <Tag :value="t('failing-ips.count', { count: ip.failures })" severity="danger" />
            </li>
          </ul>
          <p v-else class="muted">{{ t('failing-ips.none') }}</p>
        </section>

        <section id="certificates" class="card">
          <header>
            <h2>{{ t('section.certificates') }}</h2>
          </header>
          <ul v-if="overview?.certificates?.length" class="list">
            <li v-for="cert in overview.certificates" :key="`${cert.usage}-${cert.thumbprint}`">
              <div class="list-main">
                <strong>{{
                  cert.usage === 'encryption'
                    ? t('certificates.encryption')
                    : t('certificates.signing')
                }}</strong>
                <small class="muted">
                  {{ cert.subject }}
                  <template v-if="cert.notAfter">
                    ·
                    {{ t('certificates.until', { date: formatDateTime(cert.notAfter) }) }}</template
                  >
                </small>
              </div>
              <Tag v-bind="certificateState(cert.notAfter)" />
            </li>
          </ul>
          <p v-else class="muted">{{ t('certificates.none') }}</p>
        </section>

        <section class="card">
          <header>
            <h2>{{ t('section.mail') }}</h2>
            <RouterLink :to="{ name: RouteNames.AdminMail }">{{ t('link.mail') }}</RouterLink>
          </header>
          <template v-if="overview">
            <div>
              <Tag
                :value="overview.mail.smtpConfigured ? t('mail.configured') : t('mail.log-only')"
                :severity="overview.mail.smtpConfigured ? 'success' : 'warn'"
                :icon="
                  overview.mail.smtpConfigured
                    ? 'fa-duotone fa-check'
                    : 'fa-duotone fa-triangle-exclamation'
                "
              />
            </div>
            <dl class="facts">
              <dt>{{ t('mail.last-sent') }}</dt>
              <dd>
                {{
                  overview.mail.lastSentAt
                    ? formatDateTime(overview.mail.lastSentAt)
                    : t('mail.none')
                }}
              </dd>
              <template v-if="overview.mail.lastFailedAt">
                <dt>{{ t('mail.last-failed') }}</dt>
                <dd>
                  {{ formatDateTime(overview.mail.lastFailedAt) }}
                  <small v-if="overview.mail.lastError" class="error-text">{{
                    overview.mail.lastError
                  }}</small>
                </dd>
              </template>
            </dl>
            <small class="muted">{{ t('mail.since-start') }}</small>
          </template>
        </section>

        <section class="card wide">
          <header>
            <h2>{{ t('section.activity') }}</h2>
            <RouterLink :to="{ name: RouteNames.AdminAuditLogs }">{{
              t('link.audit-logs')
            }}</RouterLink>
          </header>
          <ul v-if="overview?.recentAdminActivity?.length" class="list">
            <li v-for="entry in overview.recentAdminActivity" :key="entry.id">
              <div class="list-main">
                <span>
                  <i
                    :class="
                      entry.success
                        ? 'fa-duotone fa-circle-check success'
                        : 'fa-duotone fa-circle-xmark failure'
                    "
                    :aria-label="entry.success ? t('activity.succeeded') : t('activity.failed')"
                  ></i>
                  {{ eventLabel(entry.eventName) }}
                  <template v-if="entry.userEmail">· {{ entry.userEmail }}</template>
                </span>
                <small class="muted">
                  {{
                    t('activity.by', {
                      actor: entry.actorEmail ?? entry.actorClientId ?? t('activity.system'),
                      date: formatDateTime(entry.timestamp),
                    })
                  }}
                </small>
              </div>
            </li>
          </ul>
          <p v-else class="muted">{{ t('activity.none') }}</p>
        </section>
      </div>
    </div>
  </AdminPage>
</template>

<style lang="scss" scoped>
.overview {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.warnings {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;

  :deep(.p-message-text) {
    display: flex;
    flex-wrap: wrap;
    gap: 0.25rem 0.75rem;
    align-items: baseline;
  }
}

.warning-link {
  font-weight: 600;
  color: inherit;
}

.tiles {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 13rem), 1fr));
  gap: 0.75rem;
}

.cards {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 22rem), 1fr));
  gap: 1rem;
}

.card {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  padding: 1rem 1.1rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-content-border-radius, 6px);
  min-width: 0;

  &.wide {
    grid-column: 1 / -1;
  }

  header {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 0.75rem;
    flex-wrap: wrap;

    a {
      font-size: 0.85rem;
    }
  }

  h2 {
    margin: 0;
    font-size: 1rem;
    font-weight: 600;
  }
}

.muted {
  margin: 0;
  color: var(--p-text-muted-color);
  font-size: 0.85rem;
}

.list {
  list-style: none;
  margin: 0;
  padding: 0;

  li {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;
    padding: 0.5rem 0;
    border-bottom: 1px solid var(--p-content-border-color);

    &:last-child {
      border-bottom: none;
    }
  }
}

.list-main {
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
  min-width: 0;
  overflow-wrap: anywhere;
}

.success {
  color: var(--p-green-500);
}

.failure {
  color: var(--p-red-500);
}

.facts {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 0.4rem 1rem;
  margin: 0;

  dt {
    color: var(--p-text-muted-color);
    font-size: 0.9rem;
  }

  dd {
    margin: 0;
    display: flex;
    flex-direction: column;
    min-width: 0;
    overflow-wrap: anywhere;
  }
}

.error-text {
  color: var(--p-red-500);
}
</style>
