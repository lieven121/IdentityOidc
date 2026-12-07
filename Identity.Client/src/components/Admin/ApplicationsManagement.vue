<script setup lang="ts">
import ApplicationDialog from '@/components/Admin/ApplicationDialog.vue'
import ClientSecretDialog from '@/components/Admin/ClientSecretDialog.vue'
import {
  AdminClient,
  ApplicationDto,
  ApplicationSecretDto,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { useToast } from 'primevue'

const { t } = useTranslation('admin-apps')
const toast = useToast()
const adminClient = new AdminClient()
const { confirm } = useConfirmDialog()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const applications = ref<ApplicationDto[]>([])
const roles = ref<string[]>([])
const scopes = ref<string[]>([])
const permissions = ref<string[]>([])
const isLoading = ref(false)
const deletingId = ref<string | null>(null)
const search = ref('')
const typeFilter = ref<string | null>(null)
const sourceFilter = ref<'config' | 'custom' | null>(null)
const scopeFilter = ref<string[]>([])
const roleFilter = ref<string[]>([])
const permissionFilter = ref<string[]>([])

const toOptions = (values: string[]) => values.map((value) => ({ value, label: value }))
const typeOptions = computed(() => [
  { value: 'public', label: t('type.public') },
  { value: 'confidential', label: t('type.confidential') },
])
const sourceOptions = computed(() => [
  { value: 'config', label: t('filter.source.config'), aliases: ['configuration'] },
  { value: 'custom', label: t('filter.source.custom') },
])
// Only values some application actually has: an option that matches nothing is noise.
const usedValues = (pick: (app: ApplicationDto) => string[] | null | undefined) =>
  toOptions([...new Set(applications.value.flatMap((app) => pick(app) ?? []))].sort())
const scopeOptions = computed(() => usedValues((app) => app.scopes))
const roleOptions = computed(() => usedValues((app) => app.requiredRoles))
const permissionOptions = computed(() => usedValues((app) => app.permissions))

const filters = useGridFilters([
  {
    key: 'type',
    label: t('field.client-type'),
    icon: 'fad fa-shield-halved',
    model: typeFilter,
    empty: null,
    options: typeOptions,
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
    key: 'scope',
    label: t('field.scopes'),
    icon: 'fad fa-list-check',
    model: scopeFilter,
    empty: [],
    options: scopeOptions,
  },
  {
    key: 'role',
    label: t('field.required-roles'),
    icon: 'fad fa-key',
    model: roleFilter,
    empty: [],
    options: roleOptions,
  },
  {
    key: 'permission',
    label: t('field.permissions'),
    icon: 'fad fa-user-gear',
    model: permissionFilter,
    empty: [],
    options: permissionOptions,
  },
])

const hasAll = (values: string[] | null | undefined, wanted: string[]) =>
  wanted.every((w) => values?.includes(w))

// Free text matches name, client ID, type, scopes, permissions and required roles.
const filteredApplications = computed(() => {
  const term = search.value.trim().toLowerCase()
  return applications.value.filter(
    (app) =>
      (!term ||
        [
          app.displayName,
          app.clientId,
          app.clientType,
          ...(app.scopes ?? []),
          ...(app.permissions ?? []),
          ...(app.requiredRoles ?? []),
        ].some((value) => value?.toLowerCase().includes(term))) &&
      (typeFilter.value === null || app.clientType === typeFilter.value) &&
      (sourceFilter.value === null ||
        !!app.isConfigManaged === (sourceFilter.value === 'config')) &&
      hasAll(app.scopes, scopeFilter.value) &&
      hasAll(app.requiredRoles, roleFilter.value) &&
      hasAll(app.permissions, permissionFilter.value),
  )
})

const { copy, isSupported: canCopy } = useClipboard()
const copyClientId = async (app: ApplicationDto) => {
  await copy(app.clientId)
  toast.add({
    severity: 'info',
    summary: t('common:copy.copied.summary'),
    life: 2000,
    group: 'notifications',
  })
}

const selectedApp = ref<ApplicationDto | null>(null)
const showAppDialog = ref(false)
const issuedSecret = ref<ApplicationSecretDto | null>(null)
const showSecretDialog = ref(false)

const loadApplications = async () => {
  isLoading.value = true
  try {
    const [apps, allRoles, allScopes, allPermissions] = await Promise.all([
      adminClient.admin_GetApplications(),
      adminClient.admin_GetAllRoles(),
      adminClient.admin_GetScopes(),
      adminClient.admin_GetPermissions(),
    ])
    applications.value = apps ?? []
    roles.value = (allRoles ?? []).map((r) => r.name)
    scopes.value = allScopes ?? []
    permissions.value = allPermissions ?? []
  } catch (error) {
    console.error('Failed to load applications:', error)
    notify('error', t('toast.load-failed'))
  } finally {
    isLoading.value = false
  }
}

onMounted(() => {
  loadApplications()
})

const viewApplication = (app: ApplicationDto) => {
  selectedApp.value = app
  showAppDialog.value = true
}

const createApplication = () => {
  selectedApp.value = null
  showAppDialog.value = true
}

const handleSaved = async (secret: ApplicationSecretDto | null) => {
  notify('success', t('toast.saved'))
  if (secret?.clientSecret) {
    issuedSecret.value = secret
    showSecretDialog.value = true
  }
  await loadApplications()
}

const deleteApplication = async (app: ApplicationDto) => {
  const confirmed = await confirm({
    title: t('delete.title'),
    message: t('delete.message', { name: app.displayName ?? app.clientId }),
    confirm: { text: t('delete.submit'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return

  deletingId.value = app.clientId
  try {
    await adminClient.admin_DeleteApplication(app.clientId)
    notify('success', t('toast.deleted', { name: app.displayName ?? app.clientId }))
    await loadApplications()
  } catch (error) {
    notify('error', apiErrorMessage(error, t('toast.delete-failed')))
    console.error('Failed to delete application:', error)
  } finally {
    deletingId.value = null
  }
}
</script>

<template>
  <AdminPage :title="t('title')" :description="t('description')" icon="fa-duotone fa-box">
    <template #actions>
      <Button
        :label="t('register')"
        icon="fa-duotone fa-plus"
        severity="success"
        @click="createApplication"
      />
    </template>
    <div class="apps-content">
      <GridFilterBar
        v-model:search="search"
        :search-placeholder="t('search.placeholder')"
        :active-count="filters.activeCount.value"
        :chips="filters.chips.value"
        :tokens="filters.searchTokens.value"
        :result-count="filteredApplications.length"
        :total-count="applications.length"
        @clear="filters.clear"
        @clear-chip="filters.clearChip"
        @apply-token="filters.applyToken"
      >
        <GridFilterField :label="t('field.client-type')" icon="fad fa-shield-halved">
          <SelectButton
            v-model="typeFilter"
            :options="typeOptions"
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
        <GridFilterField :label="t('field.scopes')" icon="fad fa-list-check">
          <MultiSelect
            v-model="scopeFilter"
            :options="scopeOptions"
            option-label="label"
            option-value="value"
            filter
            display="chip"
            :placeholder="t('filter.any')"
          />
        </GridFilterField>
        <GridFilterField :label="t('field.required-roles')" icon="fad fa-key">
          <MultiSelect
            v-model="roleFilter"
            :options="roleOptions"
            option-label="label"
            option-value="value"
            filter
            display="chip"
            :placeholder="t('filter.any')"
          />
        </GridFilterField>
        <GridFilterField :label="t('field.permissions')" icon="fad fa-user-gear">
          <MultiSelect
            v-model="permissionFilter"
            :options="permissionOptions"
            option-label="label"
            option-value="value"
            filter
            display="chip"
            :placeholder="t('filter.any')"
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
            @click="loadApplications"
          />
        </template>
      </GridFilterBar>

      <DataTable
        :value="filteredApplications"
        :loading="isLoading && applications.length === 0"
        data-key="clientId"
        size="small"
        sort-field="displayName"
        :sort-order="1"
        removable-sort
        scrollable
        class="compact-table"
        :row-class="() => 'row-link'"
        @row-click="viewApplication($event.data)"
      >
        <template #empty>
          <div class="empty-state">
            <i class="fa-duotone fa-box"></i>
            <p>{{ search ? t('search.no-match', { search }) : t('empty') }}</p>
          </div>
        </template>
        <Column field="displayName" :header="t('field.display-name')" sortable>
          <template #body="{ data }">
            <span class="app-name">{{ data.displayName || data.clientId }}</span>
            <i
              v-if="data.isConfigManaged"
              v-tooltip.top="t('config-managed')"
              class="fa-duotone fa-lock config-icon"
              :aria-label="t('config-managed')"
            ></i>
          </template>
        </Column>
        <Column field="clientId" :header="t('field.client-id')" sortable>
          <template #body="{ data }">
            <span class="client-id">
              <span class="cell-mono cell-ellipsis" :title="data.clientId">{{
                data.clientId
              }}</span>
              <Button
                v-if="canCopy"
                icon="fa-duotone fa-copy"
                text
                rounded
                size="small"
                severity="secondary"
                class="copy-button"
                :aria-label="t('common:copy.tooltip', { label: t('field.client-id') })"
                @click.stop="copyClientId(data)"
              />
            </span>
          </template>
        </Column>
        <Column field="clientType" :header="t('column.type')" sortable>
          <template #body="{ data }">
            <Tag
              :value="
                data.clientType === 'confidential' ? t('type.confidential') : t('type.public')
              "
              :severity="data.clientType === 'confidential' ? 'warn' : 'info'"
            />
          </template>
        </Column>
        <Column :header="t('field.scopes')">
          <template #body="{ data }">
            <TagList :items="data.scopes" :max="2" :empty="t('scopes.default-only')" />
          </template>
        </Column>
        <Column :header="t('field.permissions')">
          <template #body="{ data }">
            <TagList :items="data.permissions" :max="1" severity="warn" empty="—" />
          </template>
        </Column>
        <Column :header="t('field.required-roles')">
          <template #body="{ data }">
            <TagList
              :items="data.requiredRoles"
              :max="2"
              severity="info"
              :empty="t('roles.any-user')"
            />
          </template>
        </Column>
        <Column header-style="width: 5rem" body-class="actions-cell">
          <template #body="{ data }">
            <div class="action-buttons" @click.stop>
              <Button
                :icon="data.isConfigManaged ? 'fa-duotone fa-eye' : 'fa-duotone fa-pen'"
                text
                rounded
                size="small"
                severity="info"
                :aria-label="data.isConfigManaged ? t('view') : t('edit')"
                @click="viewApplication(data)"
                v-tooltip.top="data.isConfigManaged ? t('view') : t('edit')"
              />
              <Button
                v-if="!data.isConfigManaged"
                icon="fa-duotone fa-trash"
                text
                rounded
                size="small"
                severity="danger"
                :aria-label="t('delete.tooltip')"
                :loading="deletingId === data.clientId"
                @click="deleteApplication(data)"
                v-tooltip.top="t('delete.tooltip')"
              />
            </div>
          </template>
        </Column>
      </DataTable>
    </div>
  </AdminPage>

  <ApplicationDialog
    v-model:visible="showAppDialog"
    :application="selectedApp"
    :roles="roles"
    :scopes="scopes"
    :permissions="permissions"
    @saved="handleSaved"
  />

  <ClientSecretDialog v-model:visible="showSecretDialog" :secret="issuedSecret" />
</template>

<style lang="scss" scoped>
@use '../Account/account-shared.scss' as *;
@use './Shared/admin-table.scss' as *;

.apps-content {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.app-name {
  font-weight: 600;
}

.config-icon {
  margin-left: 0.4rem;
  color: var(--p-text-muted-color);
  font-size: 0.75rem;
}

.client-id {
  display: inline-flex;
  align-items: center;
  gap: 0.1rem;

  .copy-button {
    width: 1.75rem;
    height: 1.75rem;
  }
}
</style>
