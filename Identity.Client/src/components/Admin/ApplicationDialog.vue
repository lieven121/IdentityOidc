<script setup lang="ts">
import {
  AdminClient,
  ApplicationDto,
  ApplicationSecretDto,
  SaveApplicationDto,
  SetClientSecretDto,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'

const visible = defineModel<boolean>('visible', { required: true })

const props = defineProps<{
  /** The application to edit, or null to register a new one. */
  application: ApplicationDto | null
  roles: string[]
  scopes: string[]
  /** External API permission scopes (admin first); confidential clients only. */
  permissions: string[]
}>()

interface Emits {
  /** After a save or secret change; carries a secret when a new one was issued. */
  (e: 'saved', secret: ApplicationSecretDto | null): void
}

const emit = defineEmits<Emits>()

const { t } = useTranslation('admin-apps')
const adminClient = new AdminClient()
const { ask, confirm } = useConfirmDialog()

const clientTypes = computed(() => [
  {
    label: t('type.public'),
    value: 'public',
    description: t('type.public.description'),
  },
  {
    label: t('type.confidential'),
    value: 'confidential',
    description: t('type.confidential.description'),
  },
])

const form = reactive({
  clientId: '',
  displayName: '',
  clientType: 'public',
  pkce: true,
  redirectUris: '',
  postLogoutRedirectUris: '',
  scopes: [] as string[],
  permissions: [] as string[],
  requiredRoles: [] as string[],
})
const customScope = ref('')
const extraScopes = ref<string[]>([])
const isSaving = ref(false)
const isChangingSecret = ref(false)
const errorMessage = ref<string | null>(null)

const isNew = computed(() => props.application === null)
const readOnly = computed(() => props.application?.isConfigManaged === true)
const isPublic = computed(() => form.clientType === 'public')
const scopeOptions = computed(() =>
  [...new Set([...props.scopes, ...extraScopes.value, ...form.scopes])]
    .filter((scope) => !props.permissions.includes(scope))
    .sort(),
)
const savedAsConfidential = computed(() => props.application?.clientType === 'confidential')
const switchingToConfidential = computed(
  () => !isNew.value && !savedAsConfidential.value && !isPublic.value,
)

watch(
  visible,
  (open) => {
    if (!open) return
    const app = props.application
    form.clientId = app?.clientId ?? ''
    form.displayName = app?.displayName ?? ''
    form.clientType = app?.clientType ?? 'public'
    form.pkce = app?.pkce ?? true
    form.redirectUris = (app?.redirectUris ?? []).join('\n')
    form.postLogoutRedirectUris = (app?.postLogoutRedirectUris ?? []).join('\n')
    form.scopes = [...(app?.scopes ?? [])]
    form.permissions = [...(app?.permissions ?? [])]
    form.requiredRoles = [...(app?.requiredRoles ?? [])]
    customScope.value = ''
    extraScopes.value = []
    errorMessage.value = null
  },
  { immediate: true },
)

const lines = (value: string) =>
  value
    .split('\n')
    .map((l) => l.trim())
    .filter((l) => l.length > 0)

// identity:users.read -> permission.identity-users-read
const permissionLabel = (scope: string) => t(`permission.${scope.replace(/[:.]/g, '-')}`)

const addCustomScope = () => {
  const scope = customScope.value.trim().toLowerCase()
  if (!scope || props.permissions.includes(scope)) return
  if (!extraScopes.value.includes(scope)) extraScopes.value.push(scope)
  if (!form.scopes.includes(scope)) form.scopes.push(scope)
  customScope.value = ''
}

const save = async () => {
  if (readOnly.value) return
  errorMessage.value = null
  isSaving.value = true
  try {
    const dto = new SaveApplicationDto({
      clientId: isNew.value ? form.clientId.trim() : undefined,
      displayName: form.displayName.trim(),
      clientType: form.clientType,
      pkce: isPublic.value || form.pkce,
      redirectUris: lines(form.redirectUris),
      postLogoutRedirectUris: lines(form.postLogoutRedirectUris),
      scopes: form.scopes,
      // Only confidential clients use client credentials.
      permissions: isPublic.value ? [] : form.permissions,
      requiredRoles: form.requiredRoles,
    })
    const result = isNew.value
      ? await adminClient.admin_CreateApplication(dto)
      : await adminClient.admin_UpdateApplication(props.application!.clientId, dto)
    visible.value = false
    emit('saved', result?.clientSecret ? result : null)
  } catch (error) {
    errorMessage.value = apiErrorMessage(error, t('dialog.save-failed'))
    console.error('Failed to save application:', error)
  } finally {
    isSaving.value = false
  }
}

const changeSecret = async (custom: boolean) => {
  const app = props.application
  if (!app) return
  errorMessage.value = null

  let clientSecret: string | undefined
  if (custom) {
    const value = await ask({
      title: t('secret.set.title'),
      message: t('secret.set.message'),
      confirm: { text: t('secret.set.submit'), severity: 'warning' },
      cancel: { text: t('common:cancel'), severity: 'secondary' },
      input: { label: t('secret.set.label'), type: 'password', autocomplete: 'new-password' },
    })
    if (value === null) return
    clientSecret = value
  } else {
    const confirmed = await confirm({
      title: t('secret.regenerate.title'),
      message: t('secret.regenerate.message', { name: app.displayName ?? app.clientId }),
      confirm: { text: t('secret.regenerate.submit'), severity: 'warning' },
      cancel: { text: t('common:cancel'), severity: 'secondary' },
    })
    if (!confirmed) return
  }

  isChangingSecret.value = true
  try {
    const result = await adminClient.admin_SetApplicationSecret(
      app.clientId,
      new SetClientSecretDto({ clientSecret }),
    )
    visible.value = false
    emit('saved', result)
  } catch (error) {
    errorMessage.value = apiErrorMessage(error, t('secret.failed'))
    console.error('Failed to change secret:', error)
  } finally {
    isChangingSecret.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    :header="isNew ? t('dialog.register-title') : application?.displayName || application?.clientId"
    :modal="true"
    :style="{ width: '50rem' }"
    :breakpoints="{ '960px': '75vw', '640px': '90vw' }"
  >
    <form class="app-form" @submit.prevent="save">
      <Message v-if="readOnly" severity="info" :closable="false">
        {{ t('dialog.read-only') }}
      </Message>
      <Message v-if="errorMessage" severity="error" :closable="false">
        {{ errorMessage }}
      </Message>

      <div class="field">
        <label for="app-display-name">{{ t('field.display-name') }}</label>
        <InputText
          id="app-display-name"
          v-model="form.displayName"
          :disabled="readOnly"
          maxlength="100"
        />
      </div>

      <div class="field">
        <label for="app-client-id">{{ t('field.client-id') }}</label>
        <InputText
          id="app-client-id"
          v-model="form.clientId"
          :disabled="!isNew"
          placeholder="my-application"
          maxlength="100"
        />
        <small v-if="isNew">{{ t('field.client-id.hint') }}</small>
      </div>

      <div class="field">
        <label>{{ t('field.client-type') }}</label>
        <SelectButton
          v-model="form.clientType"
          :options="clientTypes"
          option-label="label"
          option-value="value"
          :allow-empty="false"
          :disabled="readOnly"
        />
        <small>{{ clientTypes.find((type) => type.value === form.clientType)?.description }}</small>
        <small v-if="switchingToConfidential" class="warn">
          {{ t('field.client-type.secret-on-save') }}
        </small>
      </div>

      <div class="field checkbox-field">
        <Checkbox v-model="form.pkce" input-id="app-pkce" binary :disabled="readOnly || isPublic" />
        <label for="app-pkce">{{ isPublic ? t('field.pkce.public') : t('field.pkce') }}</label>
      </div>

      <div class="field">
        <label for="app-redirect-uris">{{ t('field.redirect-uris') }}</label>
        <Textarea
          id="app-redirect-uris"
          v-model="form.redirectUris"
          rows="3"
          auto-resize
          :disabled="readOnly"
          placeholder="https://app.example.com/oidc"
        />
        <small>{{ t('field.redirect-uris.hint') }}</small>
      </div>

      <div class="field">
        <label for="app-logout-uris">{{ t('field.post-logout-uris') }}</label>
        <Textarea
          id="app-logout-uris"
          v-model="form.postLogoutRedirectUris"
          rows="2"
          auto-resize
          :disabled="readOnly"
          placeholder="https://app.example.com"
        />
      </div>

      <div class="field">
        <label for="app-scopes">{{ t('field.scopes') }}</label>
        <MultiSelect
          id="app-scopes"
          v-model="form.scopes"
          :options="scopeOptions"
          display="chip"
          filter
          :placeholder="t('scopes.none')"
          :disabled="readOnly"
        />
        <InputGroup v-if="!readOnly">
          <InputText
            v-model="customScope"
            :placeholder="t('scopes.new')"
            @keydown.enter.prevent="addCustomScope"
          />
          <Button
            :label="t('scopes.add')"
            icon="fa-duotone fa-plus"
            severity="secondary"
            :disabled="!customScope.trim()"
            @click="addCustomScope"
          />
        </InputGroup>
        <small>{{ t('scopes.hint') }}</small>
      </div>

      <div v-if="!isPublic" class="field">
        <label>{{ t('field.permissions') }}</label>
        <div class="permission-list">
          <div v-for="permission in permissions" :key="permission" class="permission-item">
            <Checkbox
              v-model="form.permissions"
              :input-id="`app-permission-${permission}`"
              :value="permission"
              :disabled="readOnly"
            />
            <label :for="`app-permission-${permission}`">
              {{ permissionLabel(permission) }}
              <code>{{ permission }}</code>
            </label>
          </div>
        </div>
        <small>{{ t('permissions.hint') }}</small>
      </div>

      <div class="field">
        <label for="app-roles">{{ t('field.required-roles') }}</label>
        <MultiSelect
          id="app-roles"
          v-model="form.requiredRoles"
          :options="roles"
          display="chip"
          :placeholder="t('roles.any-user')"
          :disabled="readOnly"
        />
        <small>{{ t('roles.hint') }}</small>
      </div>

      <div
        v-if="!isNew && !readOnly && savedAsConfidential && !isPublic"
        class="field secret-field"
      >
        <label>{{ t('field.client-secret') }}</label>
        <div class="secret-row">
          <Tag :value="t('secret.is-set')" severity="success" icon="fa-duotone fa-lock" />
          <span class="hint">{{ t('secret.hint') }}</span>
        </div>
        <div class="secret-actions">
          <Button
            :label="t('secret.regenerate.button')"
            icon="fa-duotone fa-arrows-rotate"
            severity="warning"
            outlined
            size="small"
            :loading="isChangingSecret"
            @click="changeSecret(false)"
          />
          <Button
            :label="t('secret.set.button')"
            icon="fa-duotone fa-pen"
            severity="secondary"
            outlined
            size="small"
            :disabled="isChangingSecret"
            @click="changeSecret(true)"
          />
        </div>
      </div>

      <!-- Lets Enter in a text field submit the form. -->
      <button type="submit" hidden />
    </form>

    <template #footer>
      <Button
        :label="readOnly ? t('common:close') : t('common:cancel')"
        severity="secondary"
        text
        @click="visible = false"
      />
      <Button
        v-if="!readOnly"
        :label="isNew ? t('dialog.register') : t('common:save')"
        severity="success"
        :loading="isSaving"
        :disabled="!form.displayName.trim() || (isNew && !form.clientId.trim())"
        @click="save"
      />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
.app-form {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

.field {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;

  label {
    font-weight: 600;
    font-size: 0.9rem;
  }

  small {
    color: var(--p-slate-500);

    &.warn {
      color: var(--p-orange-500);
    }
  }
}

.checkbox-field {
  flex-direction: row;
  align-items: center;

  label {
    font-weight: normal;
  }
}

.permission-list {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}

.permission-item {
  display: flex;
  align-items: center;
  gap: 0.5rem;

  label {
    font-weight: normal;

    code {
      margin-left: 0.35rem;
      font-size: 0.8rem;
      color: var(--p-slate-500);
    }
  }
}

.secret-row {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;

  .hint {
    color: var(--p-slate-500);
    font-size: 0.9rem;
  }
}

.secret-actions {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
}
</style>
