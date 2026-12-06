<script setup lang="ts">
import { AdminClient, UserAuthorizationDto } from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { formatDateTime } from '@/components/Admin/Logs/log-format'
import { useToast } from 'primevue'

/** The user's sessions and grants (OpenIddict authorizations): revoke one, or every session. */
const props = defineProps<{ userId: string; email: string }>()

const { t } = useTranslation('admin-users')
const toast = useToast()
const { confirm } = useConfirmDialog()
const adminClient = new AdminClient()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const authorizations = ref<UserAuthorizationDto[]>([])
const isLoading = ref(false)
const busyId = ref<string | null>(null)
const isRevokingAll = ref(false)
const showRevoked = ref(false)

const visible = computed(() =>
  showRevoked.value
    ? authorizations.value
    : authorizations.value.filter((a) => a.status === 'valid'),
)
const revokedCount = computed(() => authorizations.value.filter((a) => a.status !== 'valid').length)

const load = async () => {
  isLoading.value = true
  try {
    authorizations.value = (await adminClient.admin_GetUserAuthorizations(props.userId)) ?? []
  } catch (error) {
    console.error('Failed to load authorizations:', error)
    notify('error', t('sessions.load-failed'))
  } finally {
    isLoading.value = false
  }
}

const revoke = async (authorization: UserAuthorizationDto) => {
  const confirmed = await confirm({
    title: t('sessions.revoke.title'),
    message: t('sessions.revoke.message', {
      app: authorization.applicationName ?? authorization.clientId ?? '?',
    }),
    confirm: { text: t('sessions.revoke.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  busyId.value = authorization.id
  try {
    await adminClient.admin_RevokeUserAuthorization(props.userId, authorization.id)
    notify('success', t('sessions.revoked'))
    await load()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('sessions.revoke-failed')))
  } finally {
    busyId.value = null
  }
}

const revokeAll = async () => {
  const confirmed = await confirm({
    title: t('sessions.revoke-all.title'),
    message: t('sessions.revoke-all.message', { email: props.email }),
    confirm: { text: t('sessions.revoke-all.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  isRevokingAll.value = true
  try {
    const result = await adminClient.admin_RevokeUserSessions(props.userId)
    notify(
      'success',
      t('sessions.revoke-all.done', {
        tokens: result?.tokens ?? 0,
        authorizations: result?.authorizations ?? 0,
      }),
    )
    await load()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('sessions.revoke-failed')))
  } finally {
    isRevokingAll.value = false
  }
}

onMounted(load)
</script>

<template>
  <section class="panel-card">
    <div class="sessions-header">
      <p class="hint">{{ t('sessions.description') }}</p>
      <div class="button-row">
        <div v-if="revokedCount" class="checkbox-field">
          <Checkbox v-model="showRevoked" input-id="show-revoked" binary />
          <label for="show-revoked">{{
            t('sessions.show-revoked', { count: revokedCount })
          }}</label>
        </div>
        <Button
          icon="fa-duotone fa-arrows-rotate"
          severity="secondary"
          text
          rounded
          :loading="isLoading"
          :aria-label="t('admin:action.refresh')"
          v-tooltip.top="t('admin:action.refresh')"
          @click="load"
        />
        <Button
          :label="t('sessions.revoke-all.button')"
          icon="fa-duotone fa-right-from-bracket"
          severity="danger"
          :loading="isRevokingAll"
          @click="revokeAll"
        />
      </div>
    </div>

    <DataTable
      :value="visible"
      :loading="isLoading"
      data-key="id"
      size="small"
      class="sessions-table"
    >
      <template #empty>
        <span class="muted">{{ t('sessions.none') }}</span>
      </template>
      <Column :header="t('sessions.column.application')">
        <template #body="{ data }">
          <div class="item-info">
            <strong>{{ data.applicationName ?? data.clientId ?? '?' }}</strong>
            <small v-if="data.clientId && data.clientId !== data.applicationName">{{
              data.clientId
            }}</small>
          </div>
        </template>
      </Column>
      <Column :header="t('sessions.column.scopes')">
        <template #body="{ data }">
          <div class="tags-cell">
            <Tag v-for="scope in data.scopes" :key="scope" :value="scope" severity="secondary" />
          </div>
        </template>
      </Column>
      <Column :header="t('sessions.column.created')">
        <template #body="{ data }">{{ formatDateTime(data.createdAt) }}</template>
      </Column>
      <Column :header="t('sessions.column.tokens')">
        <template #body="{ data }">{{ data.activeTokens }}</template>
      </Column>
      <Column :header="t('sessions.column.status')">
        <template #body="{ data }">
          <Tag
            :value="
              data.status === 'valid' ? t('sessions.status.valid') : t('sessions.status.revoked')
            "
            :severity="data.status === 'valid' ? 'success' : 'secondary'"
          />
          <small v-if="data.type === 'permanent'" class="muted">
            · {{ t('sessions.type.permanent') }}</small
          >
        </template>
      </Column>
      <Column header-style="width: 4rem">
        <template #body="{ data }">
          <Button
            v-if="data.status === 'valid'"
            icon="fa-duotone fa-ban"
            text
            rounded
            severity="danger"
            :loading="busyId === data.id"
            :aria-label="t('sessions.revoke.submit')"
            v-tooltip.top="t('sessions.revoke.submit')"
            @click="revoke(data)"
          />
        </template>
      </Column>
    </DataTable>
  </section>
</template>

<style lang="scss" scoped>
@use './user-detail.scss' as *;

.sessions-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  flex-wrap: wrap;
}

.sessions-table {
  min-width: 0;
  overflow-x: auto;
}
</style>
