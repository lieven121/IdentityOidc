<script setup lang="ts">
import ApplicationDialog from '@/components/Account/Admin/ApplicationDialog.vue'
import ClientSecretDialog from '@/components/Account/Admin/ClientSecretDialog.vue'
import CopyField from '@/components/Common/CopyField.vue'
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

// Matches name, client ID, type, scopes and required roles.
const filteredApplications = computed(() => {
  const term = search.value.trim().toLowerCase()
  if (!term) return applications.value
  return applications.value.filter((app) =>
    [
      app.displayName,
      app.clientId,
      app.clientType,
      ...(app.scopes ?? []),
      ...(app.permissions ?? []),
      ...(app.requiredRoles ?? []),
    ].some((value) => value?.toLowerCase().includes(term)),
  )
})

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
  <Card class="account-card apps-card">
    <template #title>
      <div class="card-header with-actions">
        <div class="title-section">
          <i class="fa-duotone fa-box"></i>
          <h1>{{ t('title') }}</h1>
        </div>
        <Button
          :label="t('register')"
          icon="fa-duotone fa-plus"
          severity="success"
          @click="createApplication"
        />
      </div>
    </template>
    <template #content>
      <div class="apps-content">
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

        <div v-if="isLoading && applications.length === 0" class="loading-state">
          <ProgressSpinner />
          <p>{{ t('loading') }}</p>
        </div>

        <template v-else>
          <template v-for="(app, index) in filteredApplications" :key="app.clientId">
            <Divider v-if="index > 0" />

            <div class="app-section">
              <div class="subsection-header">
                <div class="subsection-title">
                  <h3>{{ app.displayName || app.clientId }}</h3>
                  <Tag
                    :value="
                      app.clientType === 'confidential' ? t('type.confidential') : t('type.public')
                    "
                    :severity="app.clientType === 'confidential' ? 'warn' : 'info'"
                  />
                  <Tag
                    v-if="app.isConfigManaged"
                    :value="t('config-managed')"
                    severity="secondary"
                    icon="fa-duotone fa-lock"
                  />
                </div>
                <div class="subsection-actions">
                  <Button
                    :icon="app.isConfigManaged ? 'fa-duotone fa-eye' : 'fa-duotone fa-pen'"
                    text
                    rounded
                    severity="info"
                    @click="viewApplication(app)"
                    v-tooltip.top="app.isConfigManaged ? t('view') : t('edit')"
                  />
                  <Button
                    v-if="!app.isConfigManaged"
                    icon="fa-duotone fa-trash"
                    text
                    rounded
                    severity="danger"
                    :loading="deletingId === app.clientId"
                    @click="deleteApplication(app)"
                    v-tooltip.top="t('delete.tooltip')"
                  />
                </div>
              </div>

              <div class="app-details-section">
                <CopyField :label="t('field.client-id')" :value="app.clientId" />

                <div class="detail-item">
                  <label>{{ t('field.scopes') }}</label>
                  <div class="roles-section">
                    <Tag
                      v-for="scope in app.scopes"
                      :key="scope"
                      :value="scope"
                      severity="secondary"
                    />
                    <span v-if="!app.scopes?.length" class="no-roles">{{
                      t('scopes.default-only')
                    }}</span>
                  </div>
                </div>

                <div v-if="app.permissions?.length" class="detail-item">
                  <label>{{ t('field.permissions') }}</label>
                  <div class="roles-section">
                    <Tag
                      v-for="permission in app.permissions"
                      :key="permission"
                      :value="permission"
                      severity="warn"
                      icon="fa-duotone fa-key"
                    />
                  </div>
                </div>

                <div class="detail-item">
                  <label>{{
                    t('field.required-roles-count', { count: app.requiredRoles?.length || 0 })
                  }}</label>
                  <div class="roles-section">
                    <Tag v-for="role in app.requiredRoles" :key="role" :value="role" />
                    <span v-if="!app.requiredRoles?.length" class="no-roles">
                      {{ t('roles.none-required') }}
                    </span>
                  </div>
                </div>
              </div>
            </div>
          </template>

          <div v-if="filteredApplications.length === 0" class="empty-state">
            <i class="fa-duotone fa-box"></i>
            <p>{{ search ? t('search.no-match', { search }) : t('empty') }}</p>
          </div>
        </template>
      </div>
    </template>
  </Card>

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
@use '../account-shared.scss' as *;

.apps-card {
  height: 100%;
  overflow: hidden;
  display: flex;
  flex-direction: column;
}

.apps-content {
  display: flex;
  flex-direction: column;
  gap: 0;
}

.search-bar {
  margin: 1rem 0 0.5rem;
}

.app-section {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.app-details-section {
  display: flex;
  flex-direction: column;
  gap: 1rem;
  padding-bottom: 0.5rem;
}

.detail-item {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;

  label {
    font-weight: 600;
    font-size: 0.9rem;
    color: var(--text-color-secondary);
  }

  .roles-section {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;

    .no-roles {
      color: var(--text-color-secondary);
      font-size: 0.9rem;
      padding: 0.5rem 0;
    }
  }
}
</style>
