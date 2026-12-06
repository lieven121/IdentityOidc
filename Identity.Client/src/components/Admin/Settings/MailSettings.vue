<script setup lang="ts">
import {
  AdminClient,
  MailPreviewDto,
  MailSettingsDto,
  SaveMailSettingsDto,
  SendTestMailDto,
} from '@/resources/api-clients/identity-api-client'
import { currentLanguage } from '@/plugins/i18n'
import { useUserStore } from '@/stores/user'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { formatDateTime } from '../Logs/log-format'
import { useToast } from 'primevue'

/**
 * Settings > Mail (settings/mail): the SMTP server, saved in the database on top of the Email
 * section of appsettings. The password is write-only. Also a test mail and template previews.
 */
const { t } = useTranslation('admin-settings')
const toast = useToast()
const { confirm } = useConfirmDialog()
const userStore = useUserStore()
const adminClient = new AdminClient()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const securityOptions = ['Auto', 'None', 'SslOnConnect', 'StartTls', 'StartTlsWhenAvailable']

const settings = ref<MailSettingsDto | null>(null)
const form = reactive({
  smtpHost: '',
  smtpPort: 587,
  smtpUsername: '',
  smtpSecurity: 'Auto',
  from: '',
  fromName: '',
  publicUrl: '',
})
/** A new password; empty keeps the current one. */
const password = ref('')
const removePassword = ref(false)
const isLoading = ref(true)
const isSaving = ref(false)

const fill = (value: MailSettingsDto | null) => {
  settings.value = value
  if (!value) return
  form.smtpHost = value.smtpHost ?? ''
  form.smtpPort = value.smtpPort ?? 587
  form.smtpUsername = value.smtpUsername ?? ''
  form.smtpSecurity = value.smtpSecurity
  form.from = value.from ?? ''
  form.fromName = value.fromName ?? ''
  form.publicUrl = value.publicUrl ?? ''
  password.value = ''
  removePassword.value = false
}

const load = async () => {
  isLoading.value = true
  try {
    fill(await adminClient.admin_GetMailSettings())
  } catch (error) {
    console.error('Failed to load the mail settings:', error)
    notify('error', t('admin:toast.load-failed'))
  } finally {
    isLoading.value = false
  }
}
onMounted(load)

const isOverridden = (key: string) => settings.value?.overridden.includes(key) ?? false
const defaults = computed(() => settings.value?.defaults)
const passwordOverridden = computed(() => isOverridden('smtpPassword'))

const toDto = () =>
  new SaveMailSettingsDto({
    smtpHost: form.smtpHost.trim() || undefined,
    smtpPort: form.smtpPort,
    smtpUsername: form.smtpUsername.trim() || undefined,
    // undefined keeps the saved password, '' removes it.
    smtpPassword: removePassword.value ? '' : password.value || undefined,
    smtpSecurity: form.smtpSecurity,
    from: form.from.trim() || undefined,
    fromName: form.fromName.trim() || undefined,
    publicUrl: form.publicUrl.trim() || undefined,
  })

const save = async () => {
  isSaving.value = true
  try {
    fill(await adminClient.admin_SaveMailSettings(toDto()))
    notify('success', t('saved'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  } finally {
    isSaving.value = false
  }
}

const reset = async () => {
  const confirmed = await confirm({
    title: t('reset.title'),
    message: t('reset.message'),
    confirm: { text: t('reset.button'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  try {
    fill(await adminClient.admin_ResetMailSettings())
    notify('success', t('reset.done'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  }
}

// Test mail: with the values in the form (saved or not).
const testTo = ref('')
watchEffect(() => {
  if (!testTo.value && userStore.user?.email) testTo.value = userStore.user.email
})
const isTesting = ref(false)
const testResult = ref<{ success: boolean; error?: string } | null>(null)
const sendTest = async () => {
  isTesting.value = true
  testResult.value = null
  try {
    const result = await adminClient.admin_SendTestMail(
      new SendTestMailDto({ to: testTo.value.trim(), settings: toDto() }),
    )
    testResult.value = { success: result?.success === true, error: result?.error }
    // The status (last sent / last failure) changed.
    const fresh = await adminClient.admin_GetMailSettings()
    if (settings.value && fresh) {
      settings.value.lastSentAt = fresh.lastSentAt
      settings.value.lastFailedAt = fresh.lastFailedAt
      settings.value.lastError = fresh.lastError
    }
  } catch (error) {
    testResult.value = { success: false, error: apiErrorMessage(error, t('test.failed')) }
  } finally {
    isTesting.value = false
  }
}

// Preview: rendered by the server with sample data, shown in a sandboxed iframe.
const previewTemplate = ref('invite')
const previewLanguage = ref(currentLanguage.value)
const preview = ref<MailPreviewDto | null>(null)
const isPreviewLoading = ref(false)
const templateOptions = computed(() =>
  (settings.value?.templates ?? []).map((value) => ({ value, label: t(`template.${value}`) })),
)
const languageOptions = computed(() =>
  (settings.value?.languages ?? []).map((value) => ({
    value,
    label: t(`common:language.${value.toLowerCase()}`),
  })),
)
const loadPreview = async () => {
  isPreviewLoading.value = true
  try {
    preview.value = await adminClient.admin_PreviewMail(
      previewTemplate.value,
      previewLanguage.value,
    )
  } catch (error) {
    console.error('Failed to load the preview:', error)
    preview.value = null
    notify('error', t('preview.failed'))
  } finally {
    isPreviewLoading.value = false
  }
}
watch([previewTemplate, previewLanguage], loadPreview)
// Saved settings (product name, links) show in the preview.
watch(
  () => settings.value?.updatedAt,
  () => void loadPreview(),
)
onMounted(loadPreview)
</script>

<template>
  <AdminPage
    :title="t('mail.title')"
    :description="t('mail.description')"
    icon="fa-duotone fa-envelope"
    bare
  >
    <template #actions>
      <Button
        :label="t('reset.button')"
        icon="fa-duotone fa-rotate-left"
        severity="secondary"
        outlined
        :disabled="!settings || settings.overridden.length === 0"
        @click="reset"
      />
      <Button
        :label="t('common:save')"
        icon="fa-duotone fa-check"
        :loading="isSaving"
        :disabled="!settings"
        @click="save"
      />
    </template>

    <div v-if="isLoading && !settings" class="settings-loading">
      <ProgressSpinner style="width: 2.5rem; height: 2.5rem" />
    </div>
    <div v-else-if="settings" class="settings-stack">
      <div class="mail-status">
        <Tag
          v-if="settings.isSmtpConfigured"
          :value="t('mail.status.configured')"
          severity="success"
          icon="fa-duotone fa-circle-check"
        />
        <Tag
          v-else
          :value="t('mail.status.log-only')"
          severity="warn"
          icon="fa-duotone fa-file-lines"
        />
        <span class="status-text">
          {{
            settings.isSmtpConfigured
              ? t('mail.status.configured.text', {
                  host: settings.smtpHost,
                  from: settings.senderAddress,
                })
              : t('mail.status.log-only.text')
          }}
        </span>
        <span v-if="settings.lastSentAt" class="status-meta">
          {{ t('mail.status.last-sent', { time: formatDateTime(settings.lastSentAt) }) }}
        </span>
        <span v-if="settings.lastFailedAt" class="status-meta error">
          {{ t('mail.status.last-failed', { time: formatDateTime(settings.lastFailedAt) }) }}
          <template v-if="settings.lastError">: {{ settings.lastError }}</template>
        </span>
      </div>

      <form class="settings-stack" @submit.prevent="save">
        <SettingsCard :title="t('mail.smtp.title')" icon="fa-duotone fa-server">
          <SettingField
            :label="t('mail.smtp.host')"
            input-id="mail-host"
            :overridden="isOverridden('smtpHost')"
            :default-value="defaults?.smtpHost ?? null"
            :hint="t('mail.smtp.host.hint')"
          >
            <InputText
              id="mail-host"
              v-model="form.smtpHost"
              autocomplete="off"
              placeholder="smtp.example.com"
            />
          </SettingField>
          <SettingField
            :label="t('mail.smtp.port')"
            input-id="mail-port"
            :overridden="isOverridden('smtpPort')"
            :default-value="defaults?.smtpPort"
          >
            <InputNumber
              v-model="form.smtpPort"
              input-id="mail-port"
              :min="1"
              :max="65535"
              :use-grouping="false"
            />
          </SettingField>
          <SettingField
            :label="t('mail.smtp.security')"
            input-id="mail-security"
            :overridden="isOverridden('smtpSecurity')"
            :default-value="
              defaults ? t(`mail.security.${defaults.smtpSecurity.toLowerCase()}`) : undefined
            "
          >
            <Select
              v-model="form.smtpSecurity"
              input-id="mail-security"
              :options="
                securityOptions.map((value) => ({
                  value,
                  label: t(`mail.security.${value.toLowerCase()}`),
                }))
              "
              option-label="label"
              option-value="value"
            />
          </SettingField>
          <SettingField
            :label="t('mail.smtp.username')"
            input-id="mail-username"
            :overridden="isOverridden('smtpUsername')"
            :default-value="defaults?.smtpUsername ?? null"
          >
            <InputText id="mail-username" v-model="form.smtpUsername" autocomplete="off" />
          </SettingField>
          <SettingField
            :label="t('mail.smtp.password')"
            input-id="mail-password"
            :overridden="passwordOverridden"
            :hint="
              settings.hasPassword
                ? t(
                    passwordOverridden
                      ? 'mail.smtp.password.saved'
                      : 'mail.smtp.password.from-config',
                  )
                : t('mail.smtp.password.none')
            "
            class="span-all"
          >
            <Password
              v-model="password"
              input-id="mail-password"
              :feedback="false"
              toggle-mask
              :disabled="removePassword"
              :placeholder="settings.hasPassword ? t('mail.smtp.password.keep') : ''"
              :input-props="{ autocomplete: 'new-password' }"
            />
            <div v-if="passwordOverridden" class="inline-check">
              <Checkbox v-model="removePassword" input-id="mail-password-remove" binary />
              <label for="mail-password-remove">{{ t('mail.smtp.password.remove') }}</label>
            </div>
          </SettingField>
        </SettingsCard>

        <SettingsCard :title="t('mail.sender.title')" icon="fa-duotone fa-paper-plane">
          <SettingField
            :label="t('mail.sender.from')"
            input-id="mail-from"
            :overridden="isOverridden('from')"
            :default-value="defaults?.from ?? null"
            :hint="t('mail.sender.from.hint')"
          >
            <InputText id="mail-from" v-model="form.from" type="email" autocomplete="off" />
          </SettingField>
          <SettingField
            :label="t('mail.sender.name')"
            input-id="mail-from-name"
            :overridden="isOverridden('fromName')"
            :default-value="defaults?.fromName ?? null"
            :hint="t('mail.sender.name.hint')"
          >
            <InputText id="mail-from-name" v-model="form.fromName" maxlength="100" />
          </SettingField>
          <SettingField
            :label="t('mail.sender.public-url')"
            input-id="mail-public-url"
            :overridden="isOverridden('publicUrl')"
            :default-value="defaults?.publicUrl ?? null"
            :hint="
              t('mail.sender.public-url.hint', {
                url: settings.effectivePublicUrl ?? t('mail.sender.public-url.none'),
              })
            "
            class="span-all"
          >
            <InputText
              id="mail-public-url"
              v-model="form.publicUrl"
              type="url"
              placeholder="https://identity.example.com"
            />
          </SettingField>
        </SettingsCard>
        <button type="submit" hidden />
      </form>

      <SettingsCard
        :title="t('test.title')"
        :description="t('test.description')"
        icon="fa-duotone fa-flask"
      >
        <form class="test-row span-all" @submit.prevent="sendTest">
          <InputText
            v-model="testTo"
            type="email"
            :aria-label="t('test.to')"
            :placeholder="t('test.to')"
            class="test-to"
          />
          <Button
            type="submit"
            :label="t('test.send')"
            icon="fa-duotone fa-paper-plane"
            :loading="isTesting"
            :disabled="!testTo.trim()"
          />
        </form>
        <PMessage v-if="testResult?.success" severity="success" class="span-all">
          {{ t('test.sent', { to: testTo }) }}
        </PMessage>
        <PMessage v-else-if="testResult" severity="error" class="span-all">
          <div class="test-error">
            <strong>{{ t('test.failed') }}</strong>
            <code v-if="testResult.error">{{ testResult.error }}</code>
          </div>
        </PMessage>
      </SettingsCard>

      <SettingsCard
        :title="t('preview.title')"
        :description="t('preview.description')"
        icon="fa-duotone fa-eye"
      >
        <div class="preview-controls span-all">
          <Select
            v-model="previewTemplate"
            :options="templateOptions"
            option-label="label"
            option-value="value"
            :aria-label="t('preview.template')"
            class="preview-template"
          />
          <SelectButton
            v-model="previewLanguage"
            :options="languageOptions"
            option-label="label"
            option-value="value"
            :allow-empty="false"
            :aria-label="t('common:language')"
          />
        </div>
        <div class="preview-frame span-all">
          <div v-if="preview" class="preview-subject">
            <span>{{ t('preview.subject') }}</span>
            <strong>{{ preview.subject }}</strong>
          </div>
          <!-- sandbox without allow-scripts or allow-same-origin: the mail is inert. -->
          <iframe
            v-if="preview"
            :srcdoc="preview.html"
            sandbox=""
            referrerpolicy="no-referrer"
            :title="t('preview.title')"
            :class="{ loading: isPreviewLoading }"
          ></iframe>
          <div v-else class="settings-loading">
            <ProgressSpinner v-if="isPreviewLoading" style="width: 2rem; height: 2rem" />
          </div>
        </div>
      </SettingsCard>
    </div>
  </AdminPage>
</template>

<style lang="scss" scoped>
@use './settings-shared.scss' as *;

.mail-status {
  display: flex;
  align-items: center;
  gap: 0.5rem 0.75rem;
  flex-wrap: wrap;
  font-size: 0.9rem;

  .status-meta {
    color: var(--p-text-muted-color);
    font-size: 0.85rem;

    &.error {
      color: var(--p-red-500);
    }
  }
}

.inline-check {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.9rem;
}

.test-row {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;

  .test-to {
    flex: 1 1 16rem;
    min-width: 0;
  }
}

.test-error {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;

  code {
    white-space: pre-wrap;
    word-break: break-word;
  }
}

.preview-controls {
  display: flex;
  gap: 0.75rem;
  flex-wrap: wrap;
  align-items: center;

  .preview-template {
    flex: 1 1 14rem;
    min-width: 0;
  }
}

.preview-frame {
  display: flex;
  flex-direction: column;
  border: 1px solid var(--p-content-border-color);
  border-radius: 6px;
  overflow: hidden;

  .preview-subject {
    display: flex;
    gap: 0.5rem;
    flex-wrap: wrap;
    padding: 0.6rem 0.9rem;
    border-bottom: 1px solid var(--p-content-border-color);
    font-size: 0.9rem;

    span {
      color: var(--p-text-muted-color);
    }
  }

  iframe {
    width: 100%;
    height: 34rem;
    border: 0;
    background: #f4f5f7;
    transition: opacity 0.15s;

    &.loading {
      opacity: 0.5;
    }
  }
}
</style>
