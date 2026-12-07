<script setup lang="ts">
import {
  AdminClient,
  BulkRolesDto,
  BulkUsersDto,
  BulkUserResultDto,
  CreateUserDto,
  UserDto,
  UserSortField,
  UsersFilter,
  UserStatusFilter,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { RouteNames } from '@/router/routes'
import { downloadFromApi } from '@/utils/download'
import UserImportDialog from './Users/UserImportDialog.vue'
import { useToast } from 'primevue'

const { t } = useTranslation('admin-users')
const toast = useToast()
const { confirm } = useConfirmDialog()
const adminClient = new AdminClient()
const route = useRoute()

const notify = (
  severity: 'success' | 'info' | 'warn' | 'error',
  summary: string,
  detail?: string,
) => toast.add({ severity, summary, detail, life: 4000, group: 'notifications' })

// List: server-side search, filters, paging and sorting.
// ?status= and ?role= link here filtered (e.g. from the overview tiles).
const statusQueryValues: Record<string, UserStatusFilter> = {
  active: UserStatusFilter.Active,
  deactivated: UserStatusFilter.Deactivated,
  locked: UserStatusFilter.Locked,
  unconfirmed: UserStatusFilter.Unconfirmed,
  'pending-invite': UserStatusFilter.PendingInvite,
  'no-mfa': UserStatusFilter.NoTwoFactor,
}
const queryText = (value: unknown) => (typeof value === 'string' && value ? value : null)
const roleFilter = ref<string | null>(queryText(route.query.role))
const statusFilter = ref<UserStatusFilter>(
  statusQueryValues[queryText(route.query.status) ?? ''] ?? UserStatusFilter.All,
)
const selection = ref<UserDto[]>([])
const allRoles = ref<string[]>([])

const statusOptions = computed(() => [
  { label: t('status.all'), value: UserStatusFilter.All },
  { label: t('status.active'), value: UserStatusFilter.Active },
  { label: t('status.deactivated'), value: UserStatusFilter.Deactivated },
  { label: t('status.locked'), value: UserStatusFilter.Locked },
  { label: t('status.unconfirmed'), value: UserStatusFilter.Unconfirmed },
  { label: t('status.pending-invite'), value: UserStatusFilter.PendingInvite },
  { label: t('status.no-mfa'), value: UserStatusFilter.NoTwoFactor },
])

// The status values as filter options, without "All" (that is the empty filter).
const statusTokenOptions = computed(() =>
  statusOptions.value
    .filter((o) => o.value !== UserStatusFilter.All)
    .map((o) => ({
      ...o,
      aliases: Object.keys(statusQueryValues).filter((k) => statusQueryValues[k] === o.value),
    })),
)

const filters = useGridFilters([
  {
    key: 'role',
    label: t('filter.label.role'),
    icon: 'fad fa-key',
    model: roleFilter,
    empty: null,
    options: () => allRoles.value.map((role) => ({ value: role, label: role })),
  },
  {
    key: 'status',
    label: t('filter.label.status'),
    icon: 'fad fa-circle-half-stroke',
    model: statusFilter,
    empty: UserStatusFilter.All,
    options: statusTokenOptions,
  },
])

const sortFields: Record<string, UserSortField> = {
  email: UserSortField.Email,
  username: UserSortField.Username,
  emailConfirmed: UserSortField.EmailConfirmed,
  twoFactorEnabled: UserSortField.TwoFactorEnabled,
}

const table = useServerTable<UserDto>(
  (query) =>
    adminClient.admin_GetUsersSearch(
      new UsersFilter({
        search: query.search || undefined,
        role: roleFilter.value ?? undefined,
        status: statusFilter.value,
        page: query.page,
        pageSize: query.pageSize,
        sortBy: sortFields[query.sortField] ?? UserSortField.Email,
        sortDescending: query.sortDescending,
      }),
    ),
  {
    sortField: 'email',
    // ?search= links here from other admin pages (e.g. the audit log).
    initialSearch: typeof route.query.search === 'string' ? route.query.search : '',
    filters: [roleFilter, statusFilter],
    onError: () => notify('error', t('toast.load-failed')),
  },
)
const search = table.search
const loadUsers = table.reload

const loadRoles = async () => {
  try {
    allRoles.value = ((await adminClient.admin_GetAllRoles()) ?? []).map((r) => r.name)
  } catch (error) {
    console.error('Failed to load roles:', error)
  }
}

onMounted(loadRoles)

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

const bulkDelete = async () => {
  if (selection.value.length === 0) return
  const confirmed = await confirm({
    title: t('bulk.delete.title'),
    message: t('bulk.delete.message', { count: selection.value.length }),
    confirm: { text: t('bulk.delete.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  isBulkBusy.value = true
  try {
    const results = await adminClient.admin_BulkDeleteUsers(
      new BulkUsersDto({ userIds: selection.value.map((u) => u.id!) }),
    )
    reportBulk(results, 'bulk.delete.done')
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

// Global deactivation from the row: sign-in refused, sessions and tokens revoked.
const isAccountActionBusy = ref(false)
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
    if (active) await adminClient.admin_ReactivateUser(user.id!)
    else await adminClient.admin_DeactivateUser(user.id!)
    notify('success', t(`toast.${key}d`, { email: user.email }))
    await loadUsers()
  } catch (error) {
    notify('error', apiErrorMessage(error, t(`toast.${key}-failed`)))
  } finally {
    isAccountActionBusy.value = false
  }
}

// CSV export of the users matching the current search and filters.
const isExporting = ref(false)
const exportUsers = async () => {
  isExporting.value = true
  try {
    const query = table.query()
    await downloadFromApi(
      '/api/Admin/users/export',
      {
        search: query.search,
        role: roleFilter.value,
        status: statusFilter.value,
        sortBy: sortFields[query.sortField] ?? UserSortField.Email,
        sortDescending: query.sortDescending,
      },
      'users.csv',
    )
  } catch (error) {
    console.error('Export failed:', error)
    notify('error', t('export.failed'))
  } finally {
    isExporting.value = false
  }
}

// CSV import (wizard dialog).
const showImport = ref(false)

const detailRoute = (user: UserDto) => ({
  name: RouteNames.AdminUserDetail,
  params: { id: user.id },
})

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
</script>

<template>
  <AdminPage :title="t('title')" :description="t('description')" icon="fa-duotone fa-users">
    <template #actions>
      <Button
        :label="t('export.button')"
        icon="fa-duotone fa-file-export"
        severity="secondary"
        outlined
        :loading="isExporting"
        @click="exportUsers"
      />
      <Button
        :label="t('import.button')"
        icon="fa-duotone fa-file-import"
        severity="secondary"
        outlined
        @click="showImport = true"
      />
      <Button
        :label="t('add-user')"
        icon="fa-duotone fa-plus"
        severity="success"
        @click="openCreateUserDialog"
      />
    </template>

    <div class="users-content">
      <GridFilterBar
        v-model:search="search"
        :search-placeholder="t('search.placeholder')"
        :active-count="filters.activeCount.value"
        :chips="filters.chips.value"
        :tokens="filters.searchTokens.value"
        :can-reset="filters.canReset.value"
        @clear="filters.clear"
        @reset="filters.reset"
        @clear-chip="filters.clearChip"
        @apply-token="filters.applyToken"
      >
        <GridFilterField :label="t('filter.label.role')" icon="fad fa-key">
          <Select
            v-model="roleFilter"
            :options="allRoles"
            :placeholder="t('filter.role')"
            show-clear
            filter
          />
        </GridFilterField>
        <GridFilterField :label="t('filter.label.status')" icon="fad fa-circle-half-stroke">
          <Select
            v-model="statusFilter"
            :options="statusOptions"
            option-label="label"
            option-value="value"
          />
        </GridFilterField>
        <template #actions>
          <Button
            v-tooltip.top="t('admin:action.refresh')"
            icon="fa-duotone fa-arrows-rotate"
            text
            severity="secondary"
            :aria-label="t('admin:action.refresh')"
            :loading="table.isLoading.value"
            @click="table.reload()"
          />
          <span class="result-total">{{
            t('result-total', { count: table.totalRecords.value })
          }}</span>
        </template>
      </GridFilterBar>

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
          :label="t('bulk.delete.button')"
          icon="fa-duotone fa-trash"
          size="small"
          severity="danger"
          :disabled="isBulkBusy"
          @click="bulkDelete"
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
        v-bind="table.tableProps.value"
        data-key="id"
        size="small"
        class="users-table compact-table"
        @page="table.onPage"
        @sort="table.onSort"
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
            <RouterLink :to="detailRoute(data)" class="user-cell">
              <Avatar
                :label="data.username?.[0]?.toUpperCase()"
                shape="circle"
                class="user-avatar"
              />
              <span class="username">{{ data.username }}</span>
            </RouterLink>
          </template>
        </Column>
        <Column field="email" :header="t('column.email')" sortable>
          <template #body="{ data }">
            <span class="cell-ellipsis" :title="data.email">{{ data.email }}</span>
          </template>
        </Column>
        <Column :header="t('column.roles')">
          <template #body="{ data }">
            <TagList :items="data.roles" />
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
                v-tooltip.top="t('status.2fa')"
                severity="info"
                icon="fa-duotone fa-shield-check"
                :aria-label="t('status.2fa')"
              />
            </div>
          </template>
        </Column>
        <Column header-style="width: 5rem" body-class="actions-cell">
          <template #body="{ data }">
            <div class="action-buttons">
              <Button
                as="router-link"
                :to="detailRoute(data)"
                icon="fa-duotone fa-pen"
                text
                rounded
                size="small"
                severity="info"
                :aria-label="t('edit')"
                v-tooltip.top="t('edit')"
              />
              <Button
                v-if="data.deactivated"
                icon="fa-duotone fa-circle-check"
                text
                rounded
                size="small"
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
                size="small"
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
  </AdminPage>

  <UserImportDialog v-model:visible="showImport" @imported="loadUsers" />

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
</template>

<style lang="scss" scoped>
@use '../Account/account-shared.scss' as *;
@use './Shared/admin-table.scss' as *;

.users-content {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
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

.result-total {
  margin-left: auto;
  color: var(--p-text-muted-color);
  font-size: var(--font-size-base);
  white-space: nowrap;
}

.user-cell {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  white-space: nowrap;
  color: inherit;
  text-decoration: none;

  &:hover .username,
  &:focus-visible .username {
    text-decoration: underline;
  }

  .user-avatar {
    width: 1.5rem;
    height: 1.5rem;
    font-size: 0.75rem;
    background-color: var(--primary-color);
    color: var(--p-primary-contrast-color);
  }

  .username {
    font-weight: 600;
  }
}

.checkbox-field {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.create-user-form {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

.hint {
  color: var(--p-slate-500);
  margin-top: -0.75rem;
}
</style>
