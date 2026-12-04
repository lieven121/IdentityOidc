<script setup lang="ts">
import {
  AdminClient,
  BulkRolesDto,
  BulkUsersDto,
  BulkUserResultDto,
  CreateUserDto,
  ResetPasswordDto,
  UpdateUserDto2,
  UserDto,
  UserSortField,
  UsersFilter,
  UserStatusFilter,
  UserScopeBlockDto,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'
import { useToast } from 'primevue'

const { t } = useTranslation('admin-users')
const toast = useToast()
const { confirm } = useConfirmDialog()
const adminClient = new AdminClient()

const notify = (
  severity: 'success' | 'info' | 'warn' | 'error',
  summary: string,
  detail?: string,
) => toast.add({ severity, summary, detail, life: 4000, group: 'notifications' })

// List: server-side search, filters, paging and sorting.
const users = ref<UserDto[]>([])
const totalRecords = ref(0)
const isLoading = ref(false)
const search = ref('')
const roleFilter = ref<string | null>(null)
const statusFilter = ref<UserStatusFilter>(UserStatusFilter.All)
const page = ref(0)
const rows = ref(10)
const sortField = ref<string>('email')
const sortOrder = ref<1 | -1>(1)
const selection = ref<UserDto[]>([])
const allRoles = ref<string[]>([])

const statusOptions = computed(() => [
  { label: t('status.all'), value: UserStatusFilter.All },
  { label: t('status.active'), value: UserStatusFilter.Active },
  { label: t('status.deactivated'), value: UserStatusFilter.Deactivated },
  { label: t('status.locked'), value: UserStatusFilter.Locked },
])

const sortFields: Record<string, UserSortField> = {
  email: UserSortField.Email,
  username: UserSortField.Username,
  emailConfirmed: UserSortField.EmailConfirmed,
  twoFactorEnabled: UserSortField.TwoFactorEnabled,
}

let loadId = 0
const loadUsers = async () => {
  const id = ++loadId
  isLoading.value = true
  try {
    const result = await adminClient.admin_GetUsersSearch(
      new UsersFilter({
        search: search.value.trim() || undefined,
        role: roleFilter.value ?? undefined,
        status: statusFilter.value,
        page: page.value,
        pageSize: rows.value,
        sortBy: sortFields[sortField.value] ?? UserSortField.Email,
        sortDescending: sortOrder.value === -1,
      }),
    )
    if (id !== loadId) return
    users.value = result?.items ?? []
    totalRecords.value = result?.totalCount ?? 0
  } catch (error) {
    if (id !== loadId) return
    console.error('Failed to load users:', error)
    notify('error', t('toast.load-failed'))
  } finally {
    if (id === loadId) isLoading.value = false
  }
}

const reloadFromFirstPage = () => {
  page.value = 0
  loadUsers()
}

watchDebounced(search, reloadFromFirstPage, { debounce: 300 })
watch([roleFilter, statusFilter], reloadFromFirstPage)

const onPage = (event: DataTablePageEvent) => {
  page.value = event.page
  rows.value = event.rows
  loadUsers()
}

const onSort = (event: DataTableSortEvent) => {
  sortField.value = typeof event.sortField === 'string' ? event.sortField : 'email'
  sortOrder.value = event.sortOrder === -1 ? -1 : 1
  page.value = 0
  loadUsers()
}

const loadRoles = async () => {
  try {
    allRoles.value = ((await adminClient.admin_GetAllRoles()) ?? []).map((r) => r.name)
  } catch (error) {
    console.error('Failed to load roles:', error)
  }
}

onMounted(() => {
  loadUsers()
  loadRoles()
})

const statusTags = (user: UserDto) => {
  const tags: { value: string; severity: string; icon: string }[] = []
  if (user.deactivated)
    tags.push({ value: t('status.deactivated'), severity: 'danger', icon: 'fa-duotone fa-ban' })
  if (user.lockedOut)
    tags.push({ value: t('status.locked'), severity: 'warn', icon: 'fa-duotone fa-lock' })
  if (!user.emailConfirmed)
    tags.push({
      value: t('status.unconfirmed'),
      severity: 'secondary',
      icon: 'fa-duotone fa-envelope',
    })
  if (tags.length === 0)
    tags.push({ value: t('status.active'), severity: 'success', icon: 'fa-duotone fa-check' })
  return tags
}

// Bulk role assignment.
const bulkRole = ref<string | null>(null)
const isBulkBusy = ref(false)

const reportBulk = (results: BulkUserResultDto[] | null, successKey: string) => {
  const list = results ?? []
  const failed = list.filter((r) => !r.succeeded)
  const succeeded = list.length - failed.length
  if (failed.length === 0) {
    notify('success', t(successKey, { count: succeeded }))
    return
  }
  const reasons = [...new Set(failed.map((r) => t(`bulk.error.${r.error ?? 'failed'}`)))]
  notify(
    succeeded > 0 ? 'warn' : 'error',
    t('bulk.partial', { succeeded, failed: failed.length }),
    reasons.join(' '),
  )
}

const bulkSetActive = async (active: boolean) => {
  if (selection.value.length === 0) return
  const key = active ? 'bulk.reactivate' : 'bulk.deactivate'
  const confirmed = await confirm({
    title: t(`${key}.title`),
    message: t(`${key}.message`, { count: selection.value.length }),
    confirm: { text: t(`${key}.submit`), severity: active ? 'primary' : 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  isBulkBusy.value = true
  try {
    const dto = new BulkUsersDto({ userIds: selection.value.map((u) => u.id!) })
    const results = active
      ? await adminClient.admin_BulkReactivate(dto)
      : await adminClient.admin_BulkDeactivate(dto)
    reportBulk(results, `${key}.done`)
    selection.value = []
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('bulk.failed')))
  } finally {
    isBulkBusy.value = false
  }
}

const bulkInvite = async () => {
  if (selection.value.length === 0) return
  const confirmed = await confirm({
    title: t('bulk.invite.title'),
    message: t('bulk.invite.message', { count: selection.value.length }),
    confirm: { text: t('bulk.invite.submit'), severity: 'primary' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  isBulkBusy.value = true
  try {
    const results = await adminClient.admin_BulkInvite(
      new BulkUsersDto({ userIds: selection.value.map((u) => u.id!) }),
    )
    reportBulk(results, 'bulk.invite.done')
    selection.value = []
  } catch (error) {
    notify('error', apiErrorMessage(error, t('bulk.failed')))
  } finally {
    isBulkBusy.value = false
  }
}

const bulkChangeRole = async (add: boolean) => {
  const role = bulkRole.value
  if (!role || selection.value.length === 0) return
  const confirmed = await confirm({
    title: add ? t('bulk.add-role.title') : t('bulk.remove-role.title'),
    message: t(add ? 'bulk.add-role.message' : 'bulk.remove-role.message', {
      role,
      count: selection.value.length,
    }),
    confirm: { text: t('common:confirm'), severity: add ? 'primary' : 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  isBulkBusy.value = true
  try {
    const results = await adminClient.admin_BulkChangeRoles(
      new BulkRolesDto({
        userIds: selection.value.map((u) => u.id!),
        add: add ? [role] : [],
        remove: add ? [] : [role],
      }),
    )
    reportBulk(results, add ? 'bulk.add-role.done' : 'bulk.remove-role.done')
    selection.value = []
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('bulk.failed')))
  } finally {
    isBulkBusy.value = false
  }
}

// User dialog: edit, roles and account actions.
const selectedUser = ref<UserDto | null>(null)
const showUserDialog = ref(false)
const editForm = reactive({ username: '', email: '', emailConfirmed: false })
const isSavingUser = ref(false)
const userRoles = ref<string[]>([])
const roleToAdd = ref<string | null>(null)
const isUpdatingUserRoles = ref(false)
const isAccountActionBusy = ref(false)
const assignableRoles = computed(() => allRoles.value.filter((r) => !userRoles.value.includes(r)))
const isUserDirty = computed(
  () =>
    !!selectedUser.value &&
    (editForm.username.trim() !== selectedUser.value.username ||
      editForm.email.trim().toLowerCase() !== (selectedUser.value.email ?? '').toLowerCase() ||
      editForm.emailConfirmed !== selectedUser.value.emailConfirmed),
)

const setSelectedUser = (user: UserDto) => {
  selectedUser.value = new UserDto({ ...user })
  editForm.username = user.username ?? ''
  editForm.email = user.email ?? ''
  editForm.emailConfirmed = !!user.emailConfirmed
  userRoles.value = [...(user.roles ?? [])]
}

// Blocks created by machine-to-machine clients for one of their scopes.
const scopeBlocks = ref<UserScopeBlockDto[]>([])
const busyScope = ref<string | null>(null)

const loadScopeBlocks = async () => {
  if (!selectedUser.value) return
  try {
    scopeBlocks.value = (await adminClient.admin_GetScopeBlocks(selectedUser.value.id!)) ?? []
  } catch (error) {
    console.error('Failed to load scope blocks:', error)
    scopeBlocks.value = []
  }
}

const removeScopeBlock = async (block: UserScopeBlockDto) => {
  if (!selectedUser.value) return
  busyScope.value = block.scope
  try {
    await adminClient.admin_RemoveScopeBlock(selectedUser.value.id!, block.scope)
    notify('success', t('toast.scope-unblocked', { scope: block.scope }))
    await loadScopeBlocks()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.scope-unblock-failed')))
  } finally {
    busyScope.value = null
  }
}

const viewUser = (user: UserDto) => {
  setSelectedUser(user)
  roleToAdd.value = null
  scopeBlocks.value = []
  showUserDialog.value = true
  loadScopeBlocks()
}

// Global deactivation: sign-in refused, sessions and tokens revoked.
const setActive = async (user: UserDto, active: boolean) => {
  const key = active ? 'reactivate' : 'deactivate'
  const confirmed = await confirm({
    title: t(`${key}.title`),
    message: t(`${key}.message`, { email: user.email }),
    confirm: { text: t(`${key}.submit`), severity: active ? 'primary' : 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  isAccountActionBusy.value = true
  try {
    const updated = active
      ? await adminClient.admin_ReactivateUser(user.id!)
      : await adminClient.admin_DeactivateUser(user.id!)
    if (updated && selectedUser.value?.id === user.id) setSelectedUser(updated)
    notify('success', t(`toast.${key}d`, { email: user.email }))
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t(`toast.${key}-failed`)))
  } finally {
    isAccountActionBusy.value = false
  }
}

const refreshSelectedUser = async () => {
  if (!selectedUser.value) return
  try {
    setSelectedUser(await adminClient.admin_GetUserById(selectedUser.value.id!))
  } catch (error) {
    console.error('Failed to reload user:', error)
  }
}

const saveUser = async () => {
  const user = selectedUser.value
  if (!user || !isUserDirty.value) return
  isSavingUser.value = true
  try {
    const updated = await adminClient.admin_UpdateUser(
      user.id!,
      new UpdateUserDto2({
        username: editForm.username.trim() || undefined,
        email: editForm.email.trim() || undefined,
        emailConfirmed: editForm.emailConfirmed,
      }),
    )
    if (updated) setSelectedUser(updated)
    notify('success', t('toast.user-saved'))
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.user-save-failed')))
  } finally {
    isSavingUser.value = false
  }
}

const addUserToRole = async () => {
  const roleName = roleToAdd.value
  if (!selectedUser.value || !roleName) return
  isUpdatingUserRoles.value = true
  try {
    await adminClient.admin_AddUserToRoleById(selectedUser.value.id!, roleName)
    userRoles.value = [...userRoles.value, roleName].sort()
    roleToAdd.value = null
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.role-add-failed')))
  } finally {
    isUpdatingUserRoles.value = false
  }
}

const removeUserFromRole = async (roleName: string) => {
  if (!selectedUser.value) return
  isUpdatingUserRoles.value = true
  try {
    await adminClient.admin_RemoveUserFromRoleById(selectedUser.value.id!, roleName)
    userRoles.value = userRoles.value.filter((r) => r !== roleName)
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.role-remove-failed')))
  } finally {
    isUpdatingUserRoles.value = false
  }
}

const runAccountAction = async (action: () => Promise<unknown>, done: string, failed: string) => {
  isAccountActionBusy.value = true
  try {
    await action()
    notify('success', done)
    await Promise.all([refreshSelectedUser(), loadUsers()])
  } catch (error) {
    notify('error', apiErrorMessage(error, failed))
  } finally {
    isAccountActionBusy.value = false
  }
}

const resetTwoFactor = async () => {
  const user = selectedUser.value
  if (!user) return
  const confirmed = await confirm({
    title: t('reset-2fa.title'),
    message: t('reset-2fa.message', { email: user.email }),
    confirm: { text: t('reset-2fa.confirm'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await runAccountAction(
    () => adminClient.admin_ResetUser2faById(user.id!),
    t('toast.2fa-reset'),
    t('toast.2fa-reset-failed'),
  )
}

const sendInvite = async () => {
  const user = selectedUser.value
  if (!user) return
  await runAccountAction(
    () => adminClient.admin_InviteUser(user.id!),
    t('toast.invite-sent', { email: user.email }),
    t('toast.invite-failed'),
  )
}

const sendResetEmail = async () => {
  const user = selectedUser.value
  if (!user) return
  const confirmed = await confirm({
    title: t('reset-email.title'),
    message: t('reset-email.message', { email: user.email }),
    confirm: { text: t('reset-email.submit'), severity: 'warning' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  await runAccountAction(
    () =>
      adminClient.admin_ResetPassword(
        user.id!,
        new ResetPasswordDto({ newPassword: undefined, resetSilent: false }),
      ),
    t('toast.reset-email-sent', { email: user.email }),
    t('toast.reset-email-failed'),
  )
}

const unlockUser = async () => {
  const user = selectedUser.value
  if (!user) return
  await runAccountAction(
    () => adminClient.admin_UnlockUser(user.id!),
    t('toast.unlocked'),
    t('toast.unlock-failed'),
  )
}

// Create user.
const showCreateUserDialog = ref(false)
const isCreatingUser = ref(false)
const newUserForm = reactive({ email: '', username: '', password: '', sendInvite: true })

const openCreateUserDialog = () => {
  newUserForm.email = ''
  newUserForm.username = ''
  newUserForm.password = ''
  newUserForm.sendInvite = true
  showCreateUserDialog.value = true
}

const canCreateUser = computed(
  () =>
    !!newUserForm.email.trim() &&
    !!newUserForm.username.trim() &&
    (newUserForm.sendInvite || !!newUserForm.password),
)

const handleCreateUser = async () => {
  if (!canCreateUser.value) return
  isCreatingUser.value = true
  try {
    await adminClient.admin_CreateUser(
      new CreateUserDto({
        email: newUserForm.email.trim(),
        username: newUserForm.username.trim(),
        password: newUserForm.sendInvite ? '' : newUserForm.password,
        emailConfirmed: !newUserForm.sendInvite,
        sendInvite: newUserForm.sendInvite,
      }),
    )
    showCreateUserDialog.value = false
    notify('success', newUserForm.sendInvite ? t('toast.user-invited') : t('toast.user-created'))
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.user-create-failed')))
  } finally {
    isCreatingUser.value = false
  }
}

// Reset password.
const showResetPasswordDialog = ref(false)
const isResettingPassword = ref(false)
const resetPasswordForm = reactive({ newPassword: '', confirmPassword: '' })
const passwordMismatch = computed(
  () =>
    !!resetPasswordForm.confirmPassword &&
    resetPasswordForm.newPassword !== resetPasswordForm.confirmPassword,
)

const openResetPasswordDialog = () => {
  resetPasswordForm.newPassword = ''
  resetPasswordForm.confirmPassword = ''
  showResetPasswordDialog.value = true
}

const handleResetPassword = async () => {
  if (!selectedUser.value || !resetPasswordForm.newPassword || passwordMismatch.value) return
  isResettingPassword.value = true
  try {
    await adminClient.admin_ResetPassword(
      selectedUser.value.id!,
      new ResetPasswordDto({ newPassword: resetPasswordForm.newPassword, resetSilent: false }),
    )
    showResetPasswordDialog.value = false
    notify('success', t('toast.password-reset'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.password-reset-failed')))
  } finally {
    isResettingPassword.value = false
  }
}
</script>

<template>
  <Card class="account-card users-card">
    <template #title>
      <div class="card-header with-actions">
        <div class="title-section">
          <i class="fa-duotone fa-users"></i>
          <h1>{{ t('title') }}</h1>
        </div>
        <Button
          :label="t('add-user')"
          icon="fa-duotone fa-plus"
          severity="success"
          @click="openCreateUserDialog"
        />
      </div>
    </template>
    <template #content>
      <div class="users-content">
        <p class="section-description">{{ t('description') }}</p>

        <div class="search-bar">
          <InputGroup class="search-input">
            <InputGroupAddon>
              <i class="fa-duotone fa-magnifying-glass"></i>
            </InputGroupAddon>
            <InputText v-model="search" :placeholder="t('search.placeholder')" />
            <InputGroupAddon v-if="search">
              <Button
                icon="fa-duotone fa-xmark"
                text
                rounded
                severity="secondary"
                :aria-label="t('search.clear')"
                @click="search = ''"
              />
            </InputGroupAddon>
          </InputGroup>
          <Select
            v-model="roleFilter"
            :options="allRoles"
            :placeholder="t('filter.role')"
            show-clear
            class="filter-select"
          />
          <Select
            v-model="statusFilter"
            :options="statusOptions"
            option-label="label"
            option-value="value"
            class="filter-select"
          />
        </div>

        <div v-if="selection.length" class="bulk-toolbar">
          <span class="bulk-count">{{ t('bulk.selected', { count: selection.length }) }}</span>
          <Select
            v-model="bulkRole"
            :options="allRoles"
            :placeholder="t('bulk.select-role')"
            class="filter-select"
          />
          <Button
            :label="t('bulk.add-role.button')"
            icon="fa-duotone fa-plus"
            size="small"
            :disabled="!bulkRole"
            :loading="isBulkBusy"
            @click="bulkChangeRole(true)"
          />
          <Button
            :label="t('bulk.remove-role.button')"
            icon="fa-duotone fa-minus"
            size="small"
            severity="danger"
            outlined
            :disabled="!bulkRole || isBulkBusy"
            @click="bulkChangeRole(false)"
          />
          <Button
            :label="t('bulk.invite.button')"
            icon="fa-duotone fa-paper-plane"
            size="small"
            severity="secondary"
            outlined
            :disabled="isBulkBusy"
            @click="bulkInvite"
          />
          <Button
            :label="t('bulk.deactivate.button')"
            icon="fa-duotone fa-ban"
            size="small"
            severity="danger"
            outlined
            :disabled="isBulkBusy"
            @click="bulkSetActive(false)"
          />
          <Button
            :label="t('bulk.reactivate.button')"
            icon="fa-duotone fa-circle-check"
            size="small"
            severity="success"
            outlined
            :disabled="isBulkBusy"
            @click="bulkSetActive(true)"
          />
          <Button
            :label="t('bulk.clear')"
            icon="fa-duotone fa-xmark"
            size="small"
            text
            severity="secondary"
            @click="selection = []"
          />
        </div>

        <DataTable
          v-model:selection="selection"
          :value="users"
          lazy
          paginator
          :first="page * rows"
          :rows="rows"
          :total-records="totalRecords"
          :rows-per-page-options="[10, 20, 50, 100]"
          :loading="isLoading"
          :sort-field="sortField"
          :sort-order="sortOrder"
          data-key="id"
          striped-rows
          class="users-table"
          @page="onPage"
          @sort="onSort"
        >
          <template #empty>
            <div class="empty-state">
              <i class="fa-duotone fa-users"></i>
              <p>{{ t('empty') }}</p>
            </div>
          </template>
          <Column selection-mode="multiple" header-style="width: 3rem" />
          <Column field="username" :header="t('column.username')" sortable>
            <template #body="{ data }">
              <div class="user-cell">
                <Avatar
                  :label="data.username?.[0]?.toUpperCase()"
                  shape="circle"
                  style="background-color: var(--primary-color)"
                />
                <span class="username">{{ data.username }}</span>
              </div>
            </template>
          </Column>
          <Column field="email" :header="t('column.email')" sortable />
          <Column :header="t('column.roles')">
            <template #body="{ data }">
              <div class="tags-cell">
                <Tag v-for="role in data.roles" :key="role" :value="role" severity="secondary" />
              </div>
            </template>
          </Column>
          <Column :header="t('column.status')">
            <template #body="{ data }">
              <div class="tags-cell">
                <Tag
                  v-for="tag in statusTags(data)"
                  :key="tag.value"
                  :value="tag.value"
                  :severity="tag.severity"
                  :icon="tag.icon"
                />
                <Tag
                  v-if="data.twoFactorEnabled"
                  :value="t('status.2fa')"
                  severity="info"
                  icon="fa-duotone fa-shield-check"
                />
              </div>
            </template>
          </Column>
          <Column :header="t('column.actions')" header-style="width: 6rem">
            <template #body="{ data }">
              <div class="action-buttons">
                <Button
                  icon="fa-duotone fa-pen"
                  text
                  rounded
                  severity="info"
                  @click="viewUser(data)"
                  v-tooltip.top="t('edit')"
                />
                <Button
                  v-if="data.deactivated"
                  icon="fa-duotone fa-circle-check"
                  text
                  rounded
                  severity="success"
                  :disabled="isAccountActionBusy"
                  @click="setActive(data, true)"
                  v-tooltip.top="t('action.reactivate')"
                />
                <Button
                  v-else
                  icon="fa-duotone fa-ban"
                  text
                  rounded
                  severity="danger"
                  :disabled="isAccountActionBusy"
                  @click="setActive(data, false)"
                  v-tooltip.top="t('action.deactivate')"
                />
              </div>
            </template>
          </Column>
        </DataTable>
      </div>
    </template>
  </Card>

  <!-- User Details Dialog -->
  <Dialog
    v-model:visible="showUserDialog"
    :header="selectedUser?.username"
    :modal="true"
    :style="{ width: '50rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <div v-if="selectedUser" class="user-details">
      <div class="tags-cell">
        <Tag
          v-for="tag in statusTags(selectedUser)"
          :key="tag.value"
          :value="tag.value"
          :severity="tag.severity"
          :icon="tag.icon"
        />
        <Tag
          v-if="selectedUser.twoFactorEnabled"
          :value="t('status.2fa')"
          severity="info"
          icon="fa-duotone fa-shield-check"
        />
      </div>

      <form class="detail-section edit-form" @submit.prevent="saveUser">
        <h4>{{ t('dialog.account') }}</h4>
        <div class="field">
          <label for="edit-email">{{ t('field.email') }}</label>
          <InputText id="edit-email" v-model="editForm.email" type="email" />
        </div>
        <div class="field">
          <label for="edit-username">{{ t('field.username') }}</label>
          <InputText id="edit-username" v-model="editForm.username" />
        </div>
        <div class="checkbox-field">
          <Checkbox v-model="editForm.emailConfirmed" input-id="edit-email-confirmed" binary />
          <label for="edit-email-confirmed">{{ t('field.email-confirmed') }}</label>
        </div>
        <div class="actions align-right">
          <Button
            type="submit"
            :label="t('common:save')"
            icon="fa-duotone fa-check"
            severity="success"
            :disabled="!isUserDirty"
            :loading="isSavingUser"
          />
        </div>
      </form>

      <div class="detail-section">
        <h4>{{ t('dialog.roles') }}</h4>
        <div class="tags-cell">
          <Chip
            v-for="role in userRoles"
            :key="role"
            :label="role"
            :removable="!isUpdatingUserRoles"
            @remove="removeUserFromRole(role)"
          />
          <span v-if="userRoles.length === 0" class="no-roles">{{ t('dialog.no-roles') }}</span>
        </div>
        <div class="add-role">
          <Select
            v-model="roleToAdd"
            :options="assignableRoles"
            :placeholder="t('dialog.select-role')"
            :disabled="assignableRoles.length === 0"
          />
          <Button
            :label="t('dialog.add-role')"
            icon="fa-duotone fa-plus"
            size="small"
            :disabled="!roleToAdd"
            :loading="isUpdatingUserRoles"
            @click="addUserToRole"
          />
        </div>
      </div>

      <div class="detail-section">
        <h4>{{ t('scope-blocks.title') }}</h4>
        <p class="section-hint">{{ t('scope-blocks.description') }}</p>
        <ul v-if="scopeBlocks.length" class="block-list">
          <li v-for="block in scopeBlocks" :key="block.scope">
            <div class="block-info">
              <code>{{ block.scope }}</code>
              <small>{{
                t('scope-blocks.by', {
                  client: block.clientId,
                  date: block.createdAt?.toLocaleString(),
                })
              }}</small>
            </div>
            <Button
              icon="fa-duotone fa-lock-open"
              text
              rounded
              severity="secondary"
              :loading="busyScope === block.scope"
              @click="removeScopeBlock(block)"
              v-tooltip.top="t('scope-blocks.remove')"
            />
          </li>
        </ul>
        <span v-else class="no-roles">{{ t('scope-blocks.none') }}</span>
      </div>

      <div class="actions-section">
        <Button
          :label="t('action.reset-password')"
          icon="fa-duotone fa-key"
          severity="warning"
          outlined
          @click="openResetPasswordDialog"
        />
        <Button
          :label="t('action.send-reset-email')"
          icon="fa-duotone fa-envelope"
          severity="warning"
          outlined
          :disabled="isAccountActionBusy || selectedUser.deactivated"
          @click="sendResetEmail"
        />
        <Button
          :label="t('action.send-invite')"
          icon="fa-duotone fa-paper-plane"
          severity="secondary"
          outlined
          :disabled="isAccountActionBusy || selectedUser.deactivated"
          @click="sendInvite"
        />
        <Button
          :label="t('action.reset-2fa')"
          icon="fa-duotone fa-shield-xmark"
          severity="danger"
          outlined
          :disabled="isAccountActionBusy"
          @click="resetTwoFactor"
        />
        <Button
          v-if="selectedUser.lockedOut"
          :label="t('action.unlock')"
          icon="fa-duotone fa-lock-open"
          severity="secondary"
          outlined
          :loading="isAccountActionBusy"
          @click="unlockUser"
        />
        <Button
          v-if="selectedUser.deactivated"
          :label="t('action.reactivate')"
          icon="fa-duotone fa-circle-check"
          severity="success"
          outlined
          :disabled="isAccountActionBusy"
          @click="setActive(selectedUser, true)"
        />
        <Button
          v-else
          :label="t('action.deactivate')"
          icon="fa-duotone fa-ban"
          severity="danger"
          :disabled="isAccountActionBusy"
          @click="setActive(selectedUser, false)"
        />
      </div>
    </div>
  </Dialog>

  <!-- Create User Dialog -->
  <Dialog
    v-model:visible="showCreateUserDialog"
    :header="t('create.title')"
    :modal="true"
    :style="{ width: '40rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <form class="create-user-form" @submit.prevent="handleCreateUser">
      <div class="field">
        <label for="new-email">{{ t('field.email') }}</label>
        <InputText
          id="new-email"
          v-model="newUserForm.email"
          type="email"
          placeholder="user@example.com"
        />
      </div>
      <div class="field">
        <label for="new-username">{{ t('field.username') }}</label>
        <InputText id="new-username" v-model="newUserForm.username" />
      </div>
      <div class="checkbox-field">
        <Checkbox v-model="newUserForm.sendInvite" input-id="new-send-invite" binary />
        <label for="new-send-invite">{{ t('create.send-invite') }}</label>
      </div>
      <small class="hint">{{ t('create.send-invite.hint') }}</small>
      <div v-if="!newUserForm.sendInvite" class="field">
        <label for="new-password">{{ t('field.password') }}</label>
        <Password id="new-password" v-model="newUserForm.password" toggle-mask />
      </div>
      <button type="submit" hidden />
    </form>
    <template #footer>
      <Button
        :label="t('common:cancel')"
        severity="secondary"
        text
        @click="showCreateUserDialog = false"
      />
      <Button
        :label="newUserForm.sendInvite ? t('create.submit-invite') : t('create.submit')"
        icon="fa-duotone fa-plus"
        severity="success"
        :disabled="!canCreateUser"
        :loading="isCreatingUser"
        @click="handleCreateUser"
      />
    </template>
  </Dialog>

  <!-- Reset Password Dialog -->
  <Dialog
    v-model:visible="showResetPasswordDialog"
    :header="t('reset-password.title')"
    :modal="true"
    :style="{ width: '40rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <form class="reset-password-form" @submit.prevent="handleResetPassword">
      <div class="field">
        <label for="reset-new-password">{{ t('reset-password.new') }}</label>
        <Password
          id="reset-new-password"
          v-model="resetPasswordForm.newPassword"
          toggle-mask
          autocomplete="new-password"
        />
      </div>
      <div class="field">
        <label for="reset-confirm-password">{{ t('reset-password.confirm') }}</label>
        <Password
          id="reset-confirm-password"
          v-model="resetPasswordForm.confirmPassword"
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
        @click="showResetPasswordDialog = false"
      />
      <Button
        :label="t('reset-password.submit')"
        icon="fa-duotone fa-check"
        severity="warning"
        :disabled="!resetPasswordForm.newPassword || passwordMismatch"
        :loading="isResettingPassword"
        @click="handleResetPassword"
      />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
@use '../account-shared.scss' as *;

.users-card {
  height: 100%;
  overflow: hidden;
  display: flex;
  flex-direction: column;
}

.users-content {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.search-bar {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
  margin-top: 0.5rem;

  .search-input {
    flex: 2;
    min-width: 220px;
  }

  .filter-select {
    flex: 1;
    min-width: 150px;
  }
}

.bulk-toolbar {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
  padding: 0.5rem 0.75rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 6px;
  background: var(--p-highlight-background);

  .bulk-count {
    font-weight: 600;
    margin-right: 0.5rem;
  }

  .filter-select {
    min-width: 180px;
  }
}

.user-cell {
  display: flex;
  align-items: center;
  gap: 0.75rem;

  .username {
    font-weight: 600;
  }
}

.tags-cell {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
}

.no-roles {
  color: var(--p-slate-500);
  font-size: 0.9rem;
}

.user-details {
  display: flex;
  flex-direction: column;
  gap: 1.5rem;

  .detail-section {
    gap: 0.75rem;

    h4 {
      margin: 0;
      font-size: 1rem;
      font-weight: 600;
      color: var(--text-color);
    }
  }

  .add-role {
    display: flex;
    gap: 0.5rem;
    align-items: center;
    flex-wrap: wrap;
  }

  .actions-section {
    display: flex;
    gap: 0.5rem;
    flex-wrap: wrap;
    padding-top: 1rem;
    border-top: 1px solid var(--p-content-border-color);
  }
}

.section-hint {
  margin: 0;
  color: var(--p-slate-500);
  font-size: 0.85rem;
}

.block-list {
  list-style: none;
  margin: 0;
  padding: 0;

  li {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;
    padding: 0.35rem 0;
    border-bottom: 1px solid var(--p-content-border-color);

    &:last-child {
      border-bottom: none;
    }
  }

  .block-info {
    display: flex;
    flex-direction: column;

    small {
      color: var(--p-slate-500);
    }
  }
}

.checkbox-field {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.create-user-form,
.reset-password-form {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

.hint {
  color: var(--p-slate-500);
  margin-top: -0.75rem;
}

.error-text {
  color: var(--p-red-500);
}
</style>
