<script setup lang="ts">
import {
  AdminClient,
  BulkRolesDto,
  RoleInfo,
  RoleMemberDto,
  RoleNameDto,
  RoleTwoFactorDto,
  UserDto,
  UsersFilter,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { useToast } from 'primevue'

const { t } = useTranslation('admin-roles')
const toast = useToast()
const adminClient = new AdminClient()
const { ask, confirm } = useConfirmDialog()

const notify = (severity: 'success' | 'warn' | 'error', summary: string, detail?: string) =>
  toast.add({ severity, summary, detail, life: 4000, group: 'notifications' })

const roles = ref<RoleInfo[]>([])
const isLoading = ref(false)
const busyRole = ref<string | null>(null)
const search = ref('')
const twoFactorFilter = ref<boolean | null>(null)
const sourceFilter = ref<'config' | 'custom' | null>(null)
const membersFilter = ref<boolean | null>(null)

const yesNoOptions = computed(() => [
  { value: true, label: t('filter.yes') },
  { value: false, label: t('filter.no') },
])
const sourceOptions = computed(() => [
  { value: 'config', label: t('filter.source.config'), aliases: ['configuration'] },
  { value: 'custom', label: t('filter.source.custom') },
])

const filters = useGridFilters([
  {
    key: '2fa',
    label: t('filter.two-factor'),
    icon: 'fad fa-shield-check',
    model: twoFactorFilter,
    empty: null,
    options: yesNoOptions,
  },
  {
    key: 'source',
    label: t('filter.source'),
    icon: 'fad fa-lock',
    model: sourceFilter,
    empty: null,
    options: sourceOptions,
  },
  {
    key: 'members',
    label: t('filter.has-members'),
    icon: 'fad fa-users',
    model: membersFilter,
    empty: null,
    options: yesNoOptions,
  },
])

const filteredRoles = computed(() => {
  const term = search.value.trim().toLowerCase()
  return roles.value.filter(
    (role) =>
      (!term || role.name.toLowerCase().includes(term)) &&
      (twoFactorFilter.value === null || !!role.requiresTwoFactor === twoFactorFilter.value) &&
      (sourceFilter.value === null ||
        !!role.isConfigManaged === (sourceFilter.value === 'config')) &&
      (membersFilter.value === null || (role.userCount ?? 0) > 0 === membersFilter.value),
  )
})

const selectedRole = ref<RoleInfo | null>(null)
const showRoleDialog = ref(false)
const members = ref<RoleMemberDto[]>([])
const isLoadingMembers = ref(false)
const busyMemberId = ref<string | null>(null)
const usersToAdd = ref<UserDto[]>([])
const userSuggestions = ref<UserDto[]>([])
const isAddingMembers = ref(false)

const loadRoles = async () => {
  isLoading.value = true
  try {
    roles.value = (await adminClient.admin_GetAllRoles()) ?? []
  } catch (error) {
    console.error('Failed to load roles:', error)
    notify('error', t('toast.load-failed'))
  } finally {
    isLoading.value = false
  }
}

onMounted(() => {
  loadRoles()
})

const roleNameInput = computed(() => ({
  label: t('name.label'),
  placeholder: t('name.placeholder'),
}))

const createRole = async () => {
  const name = await ask({
    title: t('create.title'),
    message: t('name.rules'),
    confirm: { text: t('create.submit'), severity: 'success' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
    input: roleNameInput.value,
  })
  if (name === null) return

  try {
    await adminClient.admin_CreateRole(new RoleNameDto({ name }))
    notify('success', t('toast.created', { name }))
    await loadRoles()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.create-failed')))
  }
}

const renameRole = async (role: RoleInfo) => {
  const name = await ask({
    title: t('rename.title', { name: role.name }),
    message: t('rename.message'),
    confirm: { text: t('rename.submit'), severity: 'primary' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
    input: roleNameInput.value,
  })
  if (name === null) return

  busyRole.value = role.id
  try {
    await adminClient.admin_RenameRole(role.name, new RoleNameDto({ name }))
    notify('success', t('toast.renamed', { name }))
    await loadRoles()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.rename-failed')))
  } finally {
    busyRole.value = null
  }
}

const deleteRole = async (role: RoleInfo) => {
  const confirmed = await confirm({
    title: t('delete.title'),
    message: role.userCount
      ? t('delete.message-members', { name: role.name, count: role.userCount })
      : t('delete.message', { name: role.name }),
    confirm: { text: t('delete.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  busyRole.value = role.id
  try {
    await adminClient.admin_DeleteRole(role.name)
    notify('success', t('toast.deleted', { name: role.name }))
    await loadRoles()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.delete-failed')))
  } finally {
    busyRole.value = null
  }
}

const setTwoFactor = async (role: RoleInfo, required: boolean) => {
  const confirmed = await confirm({
    title: required ? t('two-factor.enable.title') : t('two-factor.disable.title'),
    message: t(required ? 'two-factor.enable.message' : 'two-factor.disable.message', {
      name: role.name,
      count: role.userCount,
    }),
    confirm: {
      text: required ? t('two-factor.enable.submit') : t('two-factor.disable.submit'),
      severity: required ? 'primary' : 'danger',
    },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  busyRole.value = role.id
  try {
    await adminClient.admin_SetRoleTwoFactor(role.name, new RoleTwoFactorDto({ required }))
    notify(
      'success',
      t(required ? 'toast.two-factor-enabled' : 'toast.two-factor-disabled', { name: role.name }),
    )
    await loadRoles()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.two-factor-failed')))
  } finally {
    busyRole.value = null
  }
}

const loadMembers = async () => {
  if (!selectedRole.value) return
  isLoadingMembers.value = true
  try {
    members.value = (await adminClient.admin_GetRoleMembers(selectedRole.value.name)) ?? []
  } catch (error) {
    console.error('Failed to load role members:', error)
    members.value = []
  } finally {
    isLoadingMembers.value = false
  }
}

const viewRole = async (role: RoleInfo) => {
  selectedRole.value = role
  members.value = []
  usersToAdd.value = []
  showRoleDialog.value = true
  await loadMembers()
}

// The AutoComplete has its own delay; the server search matches email or username.
let searchId = 0
const searchUsers = async (event: { query: string }) => {
  const id = ++searchId
  try {
    const page = await adminClient.admin_GetUsersSearch(
      new UsersFilter({ search: event.query, page: 0, pageSize: 10 }),
    )
    if (id !== searchId) return
    const excluded = new Set([
      ...members.value.map((m) => m.id),
      ...usersToAdd.value.map((u) => u.id),
    ])
    userSuggestions.value = (page?.items ?? []).filter((u) => u.id && !excluded.has(u.id))
  } catch (error) {
    console.error('Failed to search users:', error)
    userSuggestions.value = []
  }
}

const addMembers = async () => {
  const role = selectedRole.value
  const users = usersToAdd.value.filter((u) => typeof u === 'object' && u.id)
  if (!role || users.length === 0) return
  isAddingMembers.value = true
  try {
    const results =
      (await adminClient.admin_BulkChangeRoles(
        new BulkRolesDto({ userIds: users.map((u) => u.id!), add: [role.name], remove: [] }),
      )) ?? []
    const failed = results.filter((r) => !r.succeeded)
    if (failed.length === 0) {
      notify('success', t('toast.members-added', { count: results.length }))
    } else {
      notify(
        'warn',
        t('toast.members-partial', {
          succeeded: results.length - failed.length,
          failed: failed.length,
        }),
        [...new Set(failed.map((r) => t(`admin-users:bulk.error.${r.error ?? 'failed'}`)))].join(
          ' ',
        ),
      )
    }
    usersToAdd.value = []
    await Promise.all([loadMembers(), loadRoles()])
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.member-add-failed')))
  } finally {
    isAddingMembers.value = false
  }
}

const removeMember = async (member: RoleMemberDto) => {
  if (!selectedRole.value) return
  busyMemberId.value = member.id
  try {
    await adminClient.admin_RemoveUserFromRoleById(member.id, selectedRole.value.name)
    await Promise.all([loadMembers(), loadRoles()])
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.member-remove-failed')))
  } finally {
    busyMemberId.value = null
  }
}
</script>

<template>
  <AdminPage :title="t('title')" :description="t('description')" icon="fa-duotone fa-key">
    <template #actions>
      <Button
        :label="t('create.button')"
        icon="fa-duotone fa-plus"
        severity="success"
        @click="createRole"
      />
    </template>
    <div class="roles-content">
      <GridFilterBar
        v-model:search="search"
        :search-placeholder="t('search.placeholder')"
        :active-count="filters.activeCount.value"
        :chips="filters.chips.value"
        :tokens="filters.searchTokens.value"
        :result-count="filteredRoles.length"
        :total-count="roles.length"
        @clear="filters.clear"
        @clear-chip="filters.clearChip"
        @apply-token="filters.applyToken"
      >
        <GridFilterField :label="t('filter.two-factor')" icon="fad fa-shield-check">
          <SelectButton
            v-model="twoFactorFilter"
            :options="yesNoOptions"
            option-label="label"
            option-value="value"
          />
        </GridFilterField>
        <GridFilterField :label="t('filter.source')" icon="fad fa-lock">
          <SelectButton
            v-model="sourceFilter"
            :options="sourceOptions"
            option-label="label"
            option-value="value"
          />
        </GridFilterField>
        <GridFilterField :label="t('filter.has-members')" icon="fad fa-users">
          <SelectButton
            v-model="membersFilter"
            :options="yesNoOptions"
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
            :loading="isLoading"
            @click="loadRoles"
          />
        </template>
      </GridFilterBar>

      <DataTable
        :value="filteredRoles"
        :loading="isLoading && roles.length === 0"
        data-key="id"
        size="small"
        sort-field="name"
        :sort-order="1"
        removable-sort
        class="compact-table"
        :row-class="() => 'row-link'"
        @row-click="viewRole($event.data)"
      >
        <template #empty>
          <div class="empty-state">
            <i class="fa-duotone fa-key"></i>
            <p>{{ search ? t('search.no-match', { search }) : t('empty') }}</p>
          </div>
        </template>
        <Column field="name" :header="t('column.name')" sortable>
          <template #body="{ data }">
            <span class="role-name">{{ data.name }}</span>
          </template>
        </Column>
        <Column field="userCount" :header="t('column.members')" sortable>
          <template #body="{ data }">
            <span class="cell-muted"
              ><i class="fa-duotone fa-users"></i> {{ data.userCount ?? 0 }}</span
            >
          </template>
        </Column>
        <Column :header="t('column.flags')">
          <template #body="{ data }">
            <div class="tags-cell">
              <Tag
                v-if="data.isConfigManaged"
                v-tooltip.top="t('config-managed')"
                severity="secondary"
                icon="fa-duotone fa-lock"
                :value="t('filter.source.config')"
              />
              <Tag
                v-if="data.requiresTwoFactor"
                v-tooltip.top="
                  data.twoFactorConfigManaged ? t('two-factor.config-hint') : undefined
                "
                :value="t('two-factor.tag')"
                severity="warn"
                icon="fa-duotone fa-shield-check"
              />
            </div>
          </template>
        </Column>
        <Column :header="t('column.require-2fa')" header-style="width: 7rem">
          <template #body="{ data }">
            <div class="two-factor-toggle" v-tooltip.top="t('two-factor.toggle')" @click.stop>
              <ToggleSwitch
                :model-value="!!data.requiresTwoFactor"
                :disabled="data.twoFactorConfigManaged || busyRole === data.id"
                :aria-label="t('two-factor.toggle')"
                @update:model-value="(value: boolean) => setTwoFactor(data, value)"
              />
            </div>
          </template>
        </Column>
        <Column header-style="width: 7rem" body-class="actions-cell">
          <template #body="{ data }">
            <div class="action-buttons" @click.stop>
              <Button
                icon="fa-duotone fa-users"
                text
                rounded
                size="small"
                severity="info"
                :aria-label="t('members.tooltip')"
                @click="viewRole(data)"
                v-tooltip.top="t('members.tooltip')"
              />
              <template v-if="!data.isConfigManaged">
                <Button
                  icon="fa-duotone fa-pen"
                  text
                  rounded
                  size="small"
                  severity="secondary"
                  :aria-label="t('rename.tooltip')"
                  :disabled="busyRole === data.id"
                  @click="renameRole(data)"
                  v-tooltip.top="t('rename.tooltip')"
                />
                <Button
                  icon="fa-duotone fa-trash"
                  text
                  rounded
                  size="small"
                  severity="danger"
                  :aria-label="t('delete.tooltip')"
                  :loading="busyRole === data.id"
                  @click="deleteRole(data)"
                  v-tooltip.top="t('delete.tooltip')"
                />
              </template>
            </div>
          </template>
        </Column>
      </DataTable>
    </div>
  </AdminPage>

  <!-- Role Members Dialog -->
  <Dialog
    v-model:visible="showRoleDialog"
    :header="selectedRole ? t('members.title', { name: selectedRole.name }) : ''"
    :modal="true"
    :style="{ width: '50rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <div class="role-details">
      <div class="add-member">
        <AutoComplete
          v-model="usersToAdd"
          :suggestions="userSuggestions"
          option-label="email"
          :placeholder="t('members.search')"
          :delay="300"
          multiple
          force-selection
          fluid
          @complete="searchUsers"
        >
          <template #option="{ option }">
            <div class="user-option">
              <span>{{ option.email }}</span>
              <small>{{ option.username }}</small>
            </div>
          </template>
        </AutoComplete>
        <Button
          :label="t('members.add')"
          icon="fa-duotone fa-user-plus"
          :disabled="usersToAdd.length === 0"
          :loading="isAddingMembers"
          @click="addMembers"
        />
      </div>

      <div v-if="isLoadingMembers" class="loading-state">
        <ProgressSpinner />
      </div>

      <ul v-else-if="members.length" class="member-list">
        <li v-for="member in members" :key="member.id">
          <div class="member-info">
            <span class="email">{{ member.email }}</span>
            <small>{{ member.username }}</small>
          </div>
          <Tag
            v-if="member.isConfigManaged"
            :value="t('members.config-user')"
            severity="secondary"
            icon="fa-duotone fa-lock"
            v-tooltip.top="t('members.config-user-hint')"
          />
          <Button
            v-else
            icon="fa-duotone fa-user-minus"
            text
            rounded
            severity="danger"
            :loading="busyMemberId === member.id"
            @click="removeMember(member)"
            v-tooltip.top="t('members.remove')"
          />
        </li>
      </ul>

      <p v-else class="no-members">{{ t('members.empty') }}</p>
    </div>
  </Dialog>
</template>

<style lang="scss" scoped>
@use '../Account/account-shared.scss' as *;
@use './Shared/admin-table.scss' as *;

.roles-content {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.role-name {
  font-weight: 600;
}

.two-factor-toggle {
  display: inline-flex;
  align-items: center;
}

.role-details {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.add-member {
  display: flex;
  gap: 0.5rem;

  :deep(.p-autocomplete) {
    flex: 1;
  }
}

.user-option,
.member-info {
  display: flex;
  flex-direction: column;

  small {
    color: var(--p-slate-500);
  }
}

.member-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;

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

  .member-info {
    flex: 1;
    min-width: 0;

    .email {
      overflow: hidden;
      text-overflow: ellipsis;
    }
  }
}

.no-members {
  margin: 0;
  color: var(--p-slate-500);
}
</style>
