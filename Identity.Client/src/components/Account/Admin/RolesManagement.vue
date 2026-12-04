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

const filteredRoles = computed(() => {
  const term = search.value.trim().toLowerCase()
  return term ? roles.value.filter((role) => role.name.toLowerCase().includes(term)) : roles.value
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
  <Card class="account-card roles-card">
    <template #title>
      <div class="card-header with-actions">
        <div class="title-section">
          <i class="fa-duotone fa-key"></i>
          <h1>{{ t('title') }}</h1>
        </div>
        <Button
          :label="t('create.button')"
          icon="fa-duotone fa-plus"
          severity="success"
          @click="createRole"
        />
      </div>
    </template>
    <template #content>
      <div class="roles-content">
        <p class="section-description">{{ t('description') }}</p>

        <InputGroup class="search-bar">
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
              @click="search = ''"
            />
          </InputGroupAddon>
        </InputGroup>

        <div v-if="isLoading && roles.length === 0" class="loading-state">
          <ProgressSpinner />
          <p>{{ t('loading') }}</p>
        </div>

        <template v-else>
          <template v-for="(role, index) in filteredRoles" :key="role.id">
            <Divider v-if="index > 0" />

            <div class="role-section">
              <div class="subsection-header">
                <div class="subsection-title">
                  <h3>{{ role.name }}</h3>
                  <span class="user-count">
                    <i class="fa-duotone fa-users"></i>
                    {{ t('user-count', { count: role.userCount }) }}
                  </span>
                  <Tag
                    v-if="role.isConfigManaged"
                    :value="t('config-managed')"
                    severity="secondary"
                    icon="fa-duotone fa-lock"
                  />
                  <Tag
                    v-if="role.requiresTwoFactor"
                    :value="t('two-factor.tag')"
                    severity="warn"
                    icon="fa-duotone fa-shield-check"
                    v-tooltip.top="
                      role.twoFactorConfigManaged ? t('two-factor.config-hint') : undefined
                    "
                  />
                </div>
                <div class="subsection-actions">
                  <div class="two-factor-toggle" v-tooltip.top="t('two-factor.toggle')">
                    <ToggleSwitch
                      :model-value="!!role.requiresTwoFactor"
                      :disabled="role.twoFactorConfigManaged || busyRole === role.id"
                      :aria-label="t('two-factor.toggle')"
                      @update:model-value="(value: boolean) => setTwoFactor(role, value)"
                    />
                  </div>
                  <Button
                    icon="fa-duotone fa-users"
                    text
                    rounded
                    severity="info"
                    @click="viewRole(role)"
                    v-tooltip.top="t('members.tooltip')"
                  />
                  <template v-if="!role.isConfigManaged">
                    <Button
                      icon="fa-duotone fa-pen"
                      text
                      rounded
                      severity="secondary"
                      :disabled="busyRole === role.id"
                      @click="renameRole(role)"
                      v-tooltip.top="t('rename.tooltip')"
                    />
                    <Button
                      icon="fa-duotone fa-trash"
                      text
                      rounded
                      severity="danger"
                      :loading="busyRole === role.id"
                      @click="deleteRole(role)"
                      v-tooltip.top="t('delete.tooltip')"
                    />
                  </template>
                </div>
              </div>
            </div>
          </template>

          <div v-if="filteredRoles.length === 0" class="empty-state">
            <i class="fa-duotone fa-key"></i>
            <p>{{ search ? t('search.no-match', { search }) : t('empty') }}</p>
          </div>
        </template>
      </div>
    </template>
  </Card>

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
@use '../account-shared.scss' as *;

.roles-card {
  height: 100%;
  overflow: hidden;
  display: flex;
  flex-direction: column;
}

.roles-content {
  display: flex;
  flex-direction: column;
  gap: 0;
}

.search-bar {
  margin: 1rem 0 0.5rem;
}

.role-section {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.two-factor-toggle {
  display: flex;
  align-items: center;
  margin-right: 0.5rem;
}

.user-count {
  display: flex;
  align-items: center;
  gap: 0.4rem;
  color: var(--p-slate-500);
  font-size: 0.9rem;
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
