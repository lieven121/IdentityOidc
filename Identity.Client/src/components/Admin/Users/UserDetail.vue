<script setup lang="ts">
import {
  AdminClient,
  AuditCategory,
  PasskeyDto,
  ResetPasswordDto,
  SetUserLanguageDto,
  UpdateUserDto2,
  UserDetailDto,
  UserScopeBlockDto,
} from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { formatDateTime } from '@/components/Admin/Logs/log-format'
import AuditLogTable from '@/components/Admin/Logs/AuditLogTable.vue'
import { useToast } from 'primevue'
import UserSessionsTab from './UserSessionsTab.vue'

/**
 * Admin center user detail (/admin/users/:id): profile, roles, authentication methods,
 * sessions and grants, scope blocks, sign-in history and the danger zone (deactivate, delete).
 */
const props = defineProps<{ id: string }>()

const { t } = useTranslation('admin-users')
const toast = useToast()
const { confirm } = useConfirmDialog()
const router = useRouter()
const route = useRoute()
const breadcrumb = useAdminBreadcrumb()
const adminClient = new AdminClient()

const notify = (
  severity: 'success' | 'info' | 'warn' | 'error',
  summary: string,
  detail?: string,
) => toast.add({ severity, summary, detail, life: 4000, group: 'notifications' })

const detail = ref<UserDetailDto | null>(null)
const isLoading = ref(true)
const notFound = ref(false)

/** Only read inside v-if="detail": slots don't see template narrowing. */
const info = computed(() => detail.value as UserDetailDto)
const user = computed(() => info.value.user)

const load = async () => {
  try {
    detail.value = await adminClient.admin_GetUserDetail(props.id)
    notFound.value = !detail.value
    breadcrumb.value = detail.value?.user.email ?? null
    if (detail.value) resetEditForm()
  } catch (error) {
    notFound.value = true
    console.error('Failed to load user:', error)
  } finally {
    isLoading.value = false
  }
}

// Tabs, kept in ?tab= so a reload or a shared link opens the same tab.
const tabs = ['overview', 'roles', 'authentication', 'sessions', 'blocks', 'history', 'danger']
const tab = computed({
  get: () =>
    typeof route.query.tab === 'string' && tabs.includes(route.query.tab)
      ? route.query.tab
      : 'overview',
  set: (value: string | number) =>
    void router.replace({
      query: { ...route.query, tab: value === 'overview' ? undefined : String(value) },
    }),
})

const statusTags = computed(() => {
  if (!detail.value) return []
  const u = detail.value.user
  const tags: { value: string; severity: string; icon: string }[] = []
  if (u.deactivated)
    tags.push({ value: t('status.deactivated'), severity: 'danger', icon: 'fa-duotone fa-ban' })
  if (u.lockedOut)
    tags.push({ value: t('status.locked'), severity: 'warn', icon: 'fa-duotone fa-lock' })
  if (!u.emailConfirmed)
    tags.push({
      value: t('status.unconfirmed'),
      severity: 'secondary',
      icon: 'fa-duotone fa-envelope',
    })
  if (tags.length === 0)
    tags.push({ value: t('status.active'), severity: 'success', icon: 'fa-duotone fa-check' })
  if (detail.value.configManaged)
    tags.push({
      value: t('detail.config-managed'),
      severity: 'info',
      icon: 'fa-duotone fa-file-code',
    })
  return tags
})

const languageLabel = (code: string | null | undefined) =>
  code ? t(`common:language.${code.toLowerCase()}`) : t('detail.language.default')

// Overview: profile
const editForm = reactive({ username: '', email: '', emailConfirmed: false })
const isSaving = ref(false)
const resetEditForm = () => {
  const u = detail.value?.user
  editForm.username = u?.username ?? ''
  editForm.email = u?.email ?? ''
  editForm.emailConfirmed = !!u?.emailConfirmed
}
const isDirty = computed(
  () =>
    !!detail.value &&
    (editForm.username.trim() !== detail.value.user.username ||
      editForm.email.trim().toLowerCase() !== (detail.value.user.email ?? '').toLowerCase() ||
      editForm.emailConfirmed !== detail.value.user.emailConfirmed),
)

const saveProfile = async () => {
  if (!isDirty.value) return
  isSaving.value = true
  try {
    await adminClient.admin_UpdateUser(
      props.id,
      new UpdateUserDto2({
        username: editForm.username.trim() || undefined,
        email: editForm.email.trim() || undefined,
        emailConfirmed: editForm.emailConfirmed,
      }),
    )
    notify('success', t('toast.user-saved'))
    await load()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.user-save-failed')))
  } finally {
    isSaving.value = false
  }
}

const languageOptions = computed(() => [
  { value: '', label: t('detail.language.default') },
  ...(detail.value?.languages ?? []).map((code) => ({ value: code, label: languageLabel(code) })),
])
const changeLanguage = async (language: string) => {
  try {
    await adminClient.admin_SetUserLanguage(
      props.id,
      new SetUserLanguageDto({ language: language || undefined }),
    )
    notify('success', t('detail.language.saved'))
    await load()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('detail.language.failed')))
  }
}

// Account actions
const isBusy = ref(false)
const run = async (action: () => Promise<unknown>, done: string, failed: string) => {
  isBusy.value = true
  try {
    await action()
    notify('success', done)
    await load()
    return true
  } catch (error) {
    notify('error', apiErrorMessage(error, failed))
    return false
  } finally {
    isBusy.value = false
  }
}

const sendInvite = () =>
  run(
    () => adminClient.admin_InviteUser(props.id),
    t('toast.invite-sent', { email: user.value.email }),
    t('toast.invite-failed'),
  )

const sendResetEmail = async () => {
  const confirmed = await confirm({
    title: t('reset-email.title'),
    message: t('reset-email.message', { email: user.value.email }),
    confirm: { text: t('reset-email.submit'), severity: 'warning' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await run(
    () =>
      adminClient.admin_ResetPassword(
        props.id,
        new ResetPasswordDto({ newPassword: undefined, resetSilent: false }),
      ),
    t('toast.reset-email-sent', { email: user.value.email }),
    t('toast.reset-email-failed'),
  )
}

const unlock = () =>
  run(() => adminClient.admin_UnlockUser(props.id), t('toast.unlocked'), t('toast.unlock-failed'))

// Reset password dialog
const showResetPassword = ref(false)
const resetForm = reactive({ newPassword: '', confirmPassword: '' })
const passwordMismatch = computed(
  () => !!resetForm.confirmPassword && resetForm.newPassword !== resetForm.confirmPassword,
)
const openResetPassword = () => {
  resetForm.newPassword = ''
  resetForm.confirmPassword = ''
  showResetPassword.value = true
}
const resetPassword = async () => {
  if (!resetForm.newPassword || passwordMismatch.value) return
  const ok = await run(
    () =>
      adminClient.admin_ResetPassword(
        props.id,
        new ResetPasswordDto({ newPassword: resetForm.newPassword, resetSilent: false }),
      ),
    t('toast.password-reset'),
    t('toast.password-reset-failed'),
  )
  if (ok) showResetPassword.value = false
}

// Roles
const allRoles = ref<string[]>([])
const roleToAdd = ref<string | null>(null)
const assignableRoles = computed(() =>
  allRoles.value.filter((r) => !detail.value?.user.roles?.includes(r)),
)
const loadRoles = async () => {
  try {
    allRoles.value = ((await adminClient.admin_GetAllRoles()) ?? []).map((r) => r.name)
  } catch (error) {
    console.error('Failed to load roles:', error)
  }
}
const addRole = async () => {
  const role = roleToAdd.value
  if (!role) return
  if (
    await run(
      () => adminClient.admin_AddUserToRoleById(props.id, role),
      t('detail.roles.added', { role }),
      t('toast.role-add-failed'),
    )
  )
    roleToAdd.value = null
}
const removeRole = (role: string) =>
  run(
    () => adminClient.admin_RemoveUserFromRoleById(props.id, role),
    t('detail.roles.removed', { role }),
    t('toast.role-remove-failed'),
  )

// Authentication methods
const resetTwoFactor = async () => {
  const confirmed = await confirm({
    title: t('reset-2fa.title'),
    message: t('reset-2fa.message', { email: user.value.email }),
    confirm: { text: t('reset-2fa.confirm'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await run(
    () => adminClient.admin_ResetUser2faById(props.id),
    t('toast.2fa-reset'),
    t('toast.2fa-reset-failed'),
  )
}

const removePasskey = async (passkey: PasskeyDto) => {
  const confirmed = await confirm({
    title: t('detail.passkeys.remove.title'),
    message: t('detail.passkeys.remove.message', {
      name: passkey.name ?? passkey.id,
      email: user.value.email,
    }),
    confirm: { text: t('detail.passkeys.remove.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await run(
    () => adminClient.admin_RemoveUserPasskey(props.id, passkey.id),
    t('detail.passkeys.removed'),
    t('detail.passkeys.remove-failed'),
  )
}

// Scope blocks
const scopeBlocks = ref<UserScopeBlockDto[]>([])
const busyScope = ref<string | null>(null)
const loadScopeBlocks = async () => {
  try {
    scopeBlocks.value = (await adminClient.admin_GetScopeBlocks(props.id)) ?? []
  } catch (error) {
    console.error('Failed to load scope blocks:', error)
    scopeBlocks.value = []
  }
}
const removeScopeBlock = async (block: UserScopeBlockDto) => {
  busyScope.value = block.scope
  try {
    await adminClient.admin_RemoveScopeBlock(props.id, block.scope)
    notify('success', t('toast.scope-unblocked', { scope: block.scope }))
    await loadScopeBlocks()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.scope-unblock-failed')))
  } finally {
    busyScope.value = null
  }
}

// Danger zone
const setActive = async (active: boolean) => {
  const key = active ? 'reactivate' : 'deactivate'
  const confirmed = await confirm({
    title: t(`${key}.title`),
    message: t(`${key}.message`, { email: user.value.email }),
    confirm: { text: t(`${key}.submit`), severity: active ? 'primary' : 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await run(
    () =>
      active
        ? adminClient.admin_ReactivateUser(props.id)
        : adminClient.admin_DeactivateUser(props.id),
    t(`toast.${key}d`, { email: user.value.email }),
    t(`toast.${key}-failed`),
  )
}

const deleteUser = async () => {
  const email = user.value.email
  const confirmed = await confirm({
    title: t('delete.title'),
    message: t('delete.message', { email }),
    confirm: { text: t('delete.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  isBusy.value = true
  try {
    await adminClient.admin_DeleteUser(props.id)
    notify('success', t('toast.deleted', { email }))
    await router.push({ name: RouteNames.AdminUsers })
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.delete-failed')))
  } finally {
    isBusy.value = false
  }
}

watch(
  () => props.id,
  () => {
    isLoading.value = true
    detail.value = null
    load()
    loadScopeBlocks()
  },
)
onMounted(() => {
  load()
  loadRoles()
  loadScopeBlocks()
})
</script>

<template>
  <div v-if="isLoading && !detail" class="loading">
    <ProgressSpinner style="width: 3rem; height: 3rem" />
  </div>

  <AdminPage
    v-else-if="notFound || !detail"
    :title="t('detail.not-found')"
    icon="fa-duotone fa-user-slash"
  >
    <Button
      :label="t('detail.back')"
      icon="fa-duotone fa-arrow-left"
      severity="secondary"
      outlined
      @click="router.push({ name: RouteNames.AdminUsers })"
    />
  </AdminPage>

  <AdminPage
    v-else
    :title="user.username ?? ''"
    :description="user.email"
    icon="fa-duotone fa-user"
    bare
  >
    <template #actions>
      <Button
        :label="t('detail.back')"
        icon="fa-duotone fa-arrow-left"
        severity="secondary"
        text
        @click="router.push({ name: RouteNames.AdminUsers })"
      />
    </template>
    <template #toolbar>
      <div class="tags-cell">
        <Tag
          v-for="tag in statusTags"
          :key="tag.value"
          :value="tag.value"
          :severity="tag.severity"
          :icon="tag.icon"
        />
        <Tag
          v-if="user.twoFactorEnabled"
          :value="t('status.2fa')"
          severity="info"
          icon="fa-duotone fa-shield-check"
        />
      </div>
    </template>

    <Tabs v-model:value="tab" scrollable class="detail-tabs">
      <TabList>
        <Tab value="overview"
          ><i class="fa-duotone fa-id-card"></i> {{ t('detail.tab.overview') }}</Tab
        >
        <Tab value="roles"><i class="fa-duotone fa-key"></i> {{ t('detail.tab.roles') }}</Tab>
        <Tab value="authentication"
          ><i class="fa-duotone fa-fingerprint"></i> {{ t('detail.tab.authentication') }}</Tab
        >
        <Tab value="sessions"
          ><i class="fa-duotone fa-laptop-mobile"></i> {{ t('detail.tab.sessions') }}</Tab
        >
        <Tab value="blocks"
          ><i class="fa-duotone fa-shield-xmark"></i> {{ t('detail.tab.blocks') }}</Tab
        >
        <Tab value="history"
          ><i class="fa-duotone fa-clock-rotate-left"></i> {{ t('detail.tab.history') }}</Tab
        >
        <Tab value="danger"
          ><i class="fa-duotone fa-triangle-exclamation"></i> {{ t('detail.tab.danger') }}</Tab
        >
      </TabList>
      <TabPanels>
        <!-- Overview -->
        <TabPanel value="overview">
          <div class="panel-grid">
            <section class="panel-card">
              <h3>{{ t('dialog.account') }}</h3>
              <form class="form" @submit.prevent="saveProfile">
                <div class="field">
                  <label for="edit-email">{{ t('field.email') }}</label>
                  <InputText
                    id="edit-email"
                    v-model="editForm.email"
                    type="email"
                    :disabled="info.configManaged"
                  />
                  <small v-if="info.configManaged" class="hint">{{
                    t('detail.config-managed.hint')
                  }}</small>
                </div>
                <div class="field">
                  <label for="edit-username">{{ t('field.username') }}</label>
                  <InputText id="edit-username" v-model="editForm.username" />
                </div>
                <div class="checkbox-field">
                  <Checkbox
                    v-model="editForm.emailConfirmed"
                    input-id="edit-email-confirmed"
                    binary
                  />
                  <label for="edit-email-confirmed">{{ t('field.email-confirmed') }}</label>
                </div>
                <div class="form-actions">
                  <Button
                    :label="t('common:cancel')"
                    severity="secondary"
                    text
                    :disabled="!isDirty"
                    @click="resetEditForm"
                  />
                  <Button
                    type="submit"
                    :label="t('common:save')"
                    icon="fa-duotone fa-check"
                    severity="success"
                    :disabled="!isDirty"
                    :loading="isSaving"
                  />
                </div>
              </form>
            </section>

            <section class="panel-card">
              <h3>{{ t('detail.facts') }}</h3>
              <dl class="facts">
                <dt>{{ t('detail.language') }}</dt>
                <dd>
                  <Select
                    :model-value="user.language ?? ''"
                    :options="languageOptions"
                    option-label="label"
                    option-value="value"
                    size="small"
                    @update:model-value="changeLanguage"
                  />
                </dd>
                <dt>{{ t('detail.created') }}</dt>
                <dd>{{ info.createdAt ? formatDateTime(info.createdAt) : t('detail.unknown') }}</dd>
                <dt>{{ t('detail.last-sign-in') }}</dt>
                <dd>
                  <template v-if="info.lastSignInAt">
                    {{ formatDateTime(info.lastSignInAt) }}
                    <small v-if="info.lastSignInIp" class="muted">({{ info.lastSignInIp }})</small>
                  </template>
                  <template v-else>{{ t('detail.never') }}</template>
                </dd>
                <dt>{{ t('detail.password') }}</dt>
                <dd>
                  {{ info.hasPassword ? t('detail.password.set') : t('detail.password.none') }}
                </dd>
                <dt>{{ t('detail.failed-attempts') }}</dt>
                <dd>{{ info.accessFailedCount }}</dd>
                <template v-if="info.lockoutEnd">
                  <dt>{{ t('detail.locked-until') }}</dt>
                  <dd>{{ formatDateTime(info.lockoutEnd) }}</dd>
                </template>
                <template v-if="info.deactivatedAt">
                  <dt>{{ t('detail.deactivated-at') }}</dt>
                  <dd>{{ formatDateTime(info.deactivatedAt) }}</dd>
                </template>
              </dl>
            </section>

            <section class="panel-card span-all">
              <h3>{{ t('detail.actions') }}</h3>
              <div class="button-row">
                <Button
                  :label="t('action.reset-password')"
                  icon="fa-duotone fa-key"
                  severity="warning"
                  outlined
                  @click="openResetPassword"
                />
                <Button
                  :label="t('action.send-reset-email')"
                  icon="fa-duotone fa-envelope"
                  severity="warning"
                  outlined
                  :disabled="isBusy || user.deactivated"
                  @click="sendResetEmail"
                />
                <Button
                  :label="t('action.send-invite')"
                  icon="fa-duotone fa-paper-plane"
                  severity="secondary"
                  outlined
                  :disabled="isBusy || user.deactivated"
                  @click="sendInvite"
                />
                <Button
                  v-if="user.lockedOut"
                  :label="t('action.unlock')"
                  icon="fa-duotone fa-lock-open"
                  severity="secondary"
                  outlined
                  :loading="isBusy"
                  @click="unlock"
                />
              </div>
            </section>
          </div>
        </TabPanel>

        <!-- Roles -->
        <TabPanel value="roles">
          <section class="panel-card">
            <p v-if="info.configManaged" class="hint">{{ t('detail.roles.config-managed') }}</p>
            <div class="tags-cell">
              <Chip
                v-for="role in user.roles ?? []"
                :key="role"
                :label="role"
                :removable="!isBusy && !info.configManaged"
                @remove="removeRole(role)"
              />
              <span v-if="!user.roles?.length" class="muted">{{ t('dialog.no-roles') }}</span>
            </div>
            <div v-if="!info.configManaged" class="button-row">
              <Select
                v-model="roleToAdd"
                :options="assignableRoles"
                :placeholder="t('dialog.select-role')"
                :disabled="assignableRoles.length === 0"
              />
              <Button
                :label="t('dialog.add-role')"
                icon="fa-duotone fa-plus"
                :disabled="!roleToAdd"
                :loading="isBusy"
                @click="addRole"
              />
            </div>
          </section>
        </TabPanel>

        <!-- Authentication methods -->
        <TabPanel value="authentication">
          <div class="panel-grid">
            <section class="panel-card">
              <h3>{{ t('detail.mfa') }}</h3>
              <dl class="facts">
                <dt>{{ t('detail.mfa.required') }}</dt>
                <dd>{{ info.twoFactorRequired ? t('detail.yes') : t('detail.no') }}</dd>
                <dt>{{ t('detail.mfa.totp') }}</dt>
                <dd>
                  <Tag
                    :value="info.twoFactor.is2faEnabled ? t('detail.mfa.on') : t('detail.mfa.off')"
                    :severity="info.twoFactor.is2faEnabled ? 'success' : 'secondary'"
                  />
                </dd>
                <dt>{{ t('detail.mfa.recovery-codes') }}</dt>
                <dd>{{ info.twoFactor.recoveryCodesLeft }}</dd>
              </dl>
              <div class="button-row">
                <Button
                  :label="t('action.reset-2fa')"
                  icon="fa-duotone fa-shield-xmark"
                  severity="danger"
                  outlined
                  :disabled="isBusy"
                  @click="resetTwoFactor"
                />
              </div>
            </section>

            <section class="panel-card">
              <h3>{{ t('detail.passkeys') }}</h3>
              <ul v-if="info.passkeys?.length" class="item-list">
                <li v-for="passkey in info.passkeys" :key="passkey.id">
                  <div class="item-info">
                    <strong
                      ><i class="fa-duotone fa-fingerprint"></i>
                      {{ passkey.name ?? t('detail.passkeys.unnamed') }}</strong
                    >
                    <small>
                      {{
                        t('detail.passkeys.created', { date: formatDateTime(passkey.createdAt) })
                      }}
                      <template v-if="passkey.isBackedUp">
                        · {{ t('detail.passkeys.synced') }}</template
                      >
                    </small>
                  </div>
                  <Button
                    icon="fa-duotone fa-trash"
                    text
                    rounded
                    severity="danger"
                    :disabled="isBusy"
                    :aria-label="t('detail.passkeys.remove.submit')"
                    v-tooltip.top="t('detail.passkeys.remove.submit')"
                    @click="removePasskey(passkey)"
                  />
                </li>
              </ul>
              <span v-else class="muted">{{ t('detail.passkeys.none') }}</span>
            </section>
          </div>
        </TabPanel>

        <!-- Sessions and grants -->
        <TabPanel value="sessions">
          <UserSessionsTab v-if="tab === 'sessions'" :user-id="id" :email="user.email ?? ''" />
        </TabPanel>

        <!-- Scope blocks -->
        <TabPanel value="blocks">
          <section class="panel-card">
            <p class="hint">{{ t('scope-blocks.description') }}</p>
            <ul v-if="scopeBlocks.length" class="item-list">
              <li v-for="block in scopeBlocks" :key="block.scope">
                <div class="item-info">
                  <code>{{ block.scope }}</code>
                  <small>{{
                    t('scope-blocks.by', {
                      client: block.clientId,
                      date: formatDateTime(block.createdAt),
                    })
                  }}</small>
                </div>
                <Button
                  icon="fa-duotone fa-lock-open"
                  text
                  rounded
                  severity="secondary"
                  :loading="busyScope === block.scope"
                  :aria-label="t('scope-blocks.remove')"
                  v-tooltip.top="t('scope-blocks.remove')"
                  @click="removeScopeBlock(block)"
                />
              </li>
            </ul>
            <span v-else class="muted">{{ t('scope-blocks.none') }}</span>
          </section>
        </TabPanel>

        <!-- Sign-in history -->
        <TabPanel value="history">
          <div class="history-card">
            <AuditLogTable
              v-if="tab === 'history'"
              :categories="[AuditCategory.SignIn, AuditCategory.Token]"
              variant="sign-in"
              :user-id="id"
            />
          </div>
        </TabPanel>

        <!-- Danger zone -->
        <TabPanel value="danger">
          <section class="panel-card danger-card">
            <div class="danger-row">
              <div>
                <strong>{{
                  user.deactivated ? t('action.reactivate') : t('action.deactivate')
                }}</strong>
                <p class="hint">
                  {{
                    user.deactivated ? t('detail.danger.reactivate') : t('detail.danger.deactivate')
                  }}
                </p>
              </div>
              <Button
                v-if="user.deactivated"
                :label="t('action.reactivate')"
                icon="fa-duotone fa-circle-check"
                severity="success"
                outlined
                :disabled="isBusy"
                @click="setActive(true)"
              />
              <Button
                v-else
                :label="t('action.deactivate')"
                icon="fa-duotone fa-ban"
                severity="danger"
                outlined
                :disabled="isBusy || info.isCurrentUser"
                @click="setActive(false)"
              />
            </div>
            <div class="danger-row">
              <div>
                <strong>{{ t('action.delete') }}</strong>
                <p class="hint">
                  {{
                    info.isCurrentUser
                      ? t('detail.danger.delete-self')
                      : info.configManaged
                        ? t('detail.danger.delete-config')
                        : t('detail.danger.delete')
                  }}
                </p>
              </div>
              <Button
                :label="t('action.delete')"
                icon="fa-duotone fa-trash"
                severity="danger"
                :disabled="isBusy || info.isCurrentUser || info.configManaged"
                @click="deleteUser"
              />
            </div>
          </section>
        </TabPanel>
      </TabPanels>
    </Tabs>
  </AdminPage>

  <Dialog
    v-model:visible="showResetPassword"
    :header="t('reset-password.title')"
    modal
    :style="{ width: '40rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <form class="form" @submit.prevent="resetPassword">
      <div class="field">
        <label for="reset-new-password">{{ t('reset-password.new') }}</label>
        <Password
          id="reset-new-password"
          v-model="resetForm.newPassword"
          toggle-mask
          autocomplete="new-password"
        />
      </div>
      <div class="field">
        <label for="reset-confirm-password">{{ t('reset-password.confirm') }}</label>
        <Password
          id="reset-confirm-password"
          v-model="resetForm.confirmPassword"
          toggle-mask
          :feedback="false"
          autocomplete="new-password"
        />
        <small v-if="passwordMismatch" class="error-text">{{ t('reset-password.mismatch') }}</small>
      </div>
      <button type="submit" hidden />
    </form>
    <template #footer>
      <Button
        :label="t('common:cancel')"
        severity="secondary"
        text
        @click="showResetPassword = false"
      />
      <Button
        :label="t('reset-password.submit')"
        icon="fa-duotone fa-check"
        severity="warning"
        :disabled="!resetForm.newPassword || passwordMismatch"
        :loading="isBusy"
        @click="resetPassword"
      />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
@use './user-detail.scss' as *;

.loading {
  display: grid;
  place-items: center;
  padding: 4rem 0;
}

.detail-tabs {
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--p-content-border-radius, 6px);
  overflow: hidden;

  :deep(.p-tab) {
    display: flex;
    align-items: center;
    gap: 0.4rem;
    white-space: nowrap;
  }
}

.history-card {
  margin: -0.25rem;
}

.danger-card {
  border-color: color-mix(in srgb, var(--p-red-500) 45%, var(--p-content-border-color));
}

.danger-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  flex-wrap: wrap;
  padding: 0.5rem 0;

  & + & {
    border-top: 1px solid var(--p-content-border-color);
    padding-top: 1rem;
  }

  p {
    margin: 0.25rem 0 0;
  }
}

.error-text {
  color: var(--p-red-500);
}
</style>
