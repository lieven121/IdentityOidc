<script setup lang="ts">
import {
  AdminClient,
  SecurityPoliciesDto,
  SecurityPolicyValuesDto,
} from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { useToast } from 'primevue'

/**
 * Protection > Security policies (settings/security-policies): MFA, password and lockout rules,
 * token and invite lifetimes. Saved on top of appsettings; applied without a restart.
 */
const { t } = useTranslation('admin-settings')
const toast = useToast()
const { confirm } = useConfirmDialog()
const adminClient = new AdminClient()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

type Values = Required<Omit<SecurityPolicyValuesDto, 'init' | 'toJSON'>>

const settings = ref<SecurityPoliciesDto | null>(null)
const form = ref<Values | null>(null)
const isLoading = ref(true)
const isSaving = ref(false)

const fill = (value: SecurityPoliciesDto | null) => {
  settings.value = value
  form.value = value ? ({ ...value.values } as Values) : null
}

onMounted(async () => {
  try {
    fill(await adminClient.admin_GetSecurityPolicies())
  } catch (error) {
    console.error('Failed to load the security policies:', error)
    notify('error', t('admin:toast.load-failed'))
  } finally {
    isLoading.value = false
  }
})

const isOverridden = (key: keyof Values) => settings.value?.overridden.includes(key) ?? false
const defaultOf = (key: keyof Values) => settings.value?.defaults[key]
const isDirty = computed(
  () =>
    !!form.value &&
    !!settings.value &&
    (Object.keys(form.value) as (keyof Values)[]).some(
      (key) => form.value![key] !== settings.value!.values[key],
    ),
)

const save = async () => {
  if (!form.value) return
  isSaving.value = true
  try {
    fill(await adminClient.admin_SaveSecurityPolicies(new SecurityPolicyValuesDto(form.value)))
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
    fill(await adminClient.admin_ResetSecurityPolicies())
    notify('success', t('reset.done'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  }
}

const switches = [
  { key: 'passwordRequireUppercase', label: 'security.password.uppercase' },
  { key: 'passwordRequireLowercase', label: 'security.password.lowercase' },
  { key: 'passwordRequireDigit', label: 'security.password.digit' },
  { key: 'passwordRequireNonAlphanumeric', label: 'security.password.special' },
] as const
</script>

<template>
  <AdminPage
    :title="t('security.title')"
    :description="t('security.description')"
    icon="fa-duotone fa-shield-halved"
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
        :disabled="!form || !isDirty"
        @click="save"
      />
    </template>

    <div v-if="isLoading" class="settings-loading">
      <ProgressSpinner style="width: 2.5rem; height: 2.5rem" />
    </div>
    <form v-else-if="form && settings" class="settings-stack" @submit.prevent="save">
      <SettingsCard
        :title="t('security.mfa.title')"
        :description="t('security.mfa.description')"
        icon="fa-duotone fa-mobile-screen-button"
      >
        <SettingField
          :label="t('security.mfa.enforce')"
          input-id="policy-mfa"
          :overridden="isOverridden('enforceTwoFactor')"
          :default-value="defaultOf('enforceTwoFactor')"
          :hint="t('security.mfa.enforce.hint')"
          class="span-all"
        >
          <ToggleSwitch v-model="form.enforceTwoFactor" input-id="policy-mfa" />
        </SettingField>
        <p class="span-all roles-note">
          <i class="fa-duotone fa-circle-info" aria-hidden="true"></i>
          <span>
            {{
              settings.configTwoFactorRoles.length
                ? t('security.mfa.config-roles', {
                    roles: settings.configTwoFactorRoles.join(', '),
                  })
                : t('security.mfa.roles')
            }}
            <RouterLink :to="{ name: RouteNames.AdminRoles }">{{
              t('security.mfa.roles.link')
            }}</RouterLink>
          </span>
        </p>
      </SettingsCard>

      <SettingsCard
        :title="t('security.password.title')"
        :description="t('security.password.description')"
        icon="fa-duotone fa-key"
      >
        <SettingField
          :label="t('security.password.length')"
          input-id="policy-length"
          :overridden="isOverridden('passwordRequiredLength')"
          :default-value="defaultOf('passwordRequiredLength')"
        >
          <InputNumber
            v-model="form.passwordRequiredLength"
            input-id="policy-length"
            :min="6"
            :max="128"
            show-buttons
          />
        </SettingField>
        <SettingField
          :label="t('security.password.unique')"
          input-id="policy-unique"
          :overridden="isOverridden('passwordRequiredUniqueChars')"
          :default-value="defaultOf('passwordRequiredUniqueChars')"
        >
          <InputNumber
            v-model="form.passwordRequiredUniqueChars"
            input-id="policy-unique"
            :min="1"
            :max="form.passwordRequiredLength"
            show-buttons
          />
        </SettingField>
        <SettingField
          v-for="item in switches"
          :key="item.key"
          :label="t(item.label)"
          :input-id="`policy-${item.key}`"
          :overridden="isOverridden(item.key)"
          :default-value="defaultOf(item.key)"
        >
          <ToggleSwitch v-model="form[item.key]" :input-id="`policy-${item.key}`" />
        </SettingField>
      </SettingsCard>

      <SettingsCard
        :title="t('security.lockout.title')"
        :description="t('security.lockout.description')"
        icon="fa-duotone fa-user-lock"
      >
        <SettingField
          :label="t('security.lockout.attempts')"
          input-id="policy-attempts"
          :overridden="isOverridden('lockoutMaxFailedAttempts')"
          :default-value="defaultOf('lockoutMaxFailedAttempts')"
        >
          <InputNumber
            v-model="form.lockoutMaxFailedAttempts"
            input-id="policy-attempts"
            :min="1"
            :max="100"
            show-buttons
          />
        </SettingField>
        <SettingField
          :label="t('security.lockout.minutes')"
          input-id="policy-lockout-minutes"
          :overridden="isOverridden('lockoutMinutes')"
          :default-value="defaultOf('lockoutMinutes')"
        >
          <InputNumber
            v-model="form.lockoutMinutes"
            input-id="policy-lockout-minutes"
            :min="1"
            :max="43200"
            :suffix="` ${t('unit.minutes')}`"
            show-buttons
          />
        </SettingField>
      </SettingsCard>

      <SettingsCard
        :title="t('security.tokens.title')"
        :description="t('security.tokens.description')"
        icon="fa-duotone fa-ticket"
      >
        <SettingField
          :label="t('security.tokens.access')"
          input-id="policy-access"
          :overridden="isOverridden('accessTokenLifetimeMinutes')"
          :default-value="defaultOf('accessTokenLifetimeMinutes')"
        >
          <InputNumber
            v-model="form.accessTokenLifetimeMinutes"
            input-id="policy-access"
            :min="1"
            :max="1440"
            :suffix="` ${t('unit.minutes')}`"
            show-buttons
          />
        </SettingField>
        <SettingField
          :label="t('security.tokens.identity')"
          input-id="policy-identity"
          :overridden="isOverridden('identityTokenLifetimeMinutes')"
          :default-value="defaultOf('identityTokenLifetimeMinutes')"
        >
          <InputNumber
            v-model="form.identityTokenLifetimeMinutes"
            input-id="policy-identity"
            :min="1"
            :max="1440"
            :suffix="` ${t('unit.minutes')}`"
            show-buttons
          />
        </SettingField>
        <SettingField
          :label="t('security.tokens.refresh')"
          input-id="policy-refresh"
          :overridden="isOverridden('refreshTokenLifetimeDays')"
          :default-value="defaultOf('refreshTokenLifetimeDays')"
          :hint="t('security.tokens.refresh.hint')"
        >
          <InputNumber
            v-model="form.refreshTokenLifetimeDays"
            input-id="policy-refresh"
            :min="1"
            :max="365"
            :suffix="` ${t('unit.days')}`"
            show-buttons
          />
        </SettingField>
      </SettingsCard>

      <SettingsCard
        :title="t('security.invites.title')"
        :description="t('security.invites.description')"
        icon="fa-duotone fa-envelope-open-text"
      >
        <SettingField
          :label="t('security.invites.lifetime')"
          input-id="policy-invite"
          :overridden="isOverridden('inviteLifetimeDays')"
          :default-value="defaultOf('inviteLifetimeDays')"
        >
          <InputNumber
            v-model="form.inviteLifetimeDays"
            input-id="policy-invite"
            :min="1"
            :max="90"
            :suffix="` ${t('unit.days')}`"
            show-buttons
          />
        </SettingField>
      </SettingsCard>
      <button type="submit" hidden />
    </form>
  </AdminPage>
</template>

<style lang="scss" scoped>
@use './settings-shared.scss' as *;

.roles-note {
  display: flex;
  gap: 0.5rem;
  margin: 0;
  color: var(--p-text-muted-color);
  font-size: 0.88rem;

  i {
    margin-top: 0.2rem;
  }
}
</style>
