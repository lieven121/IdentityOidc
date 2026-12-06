<script setup lang="ts">
import {
  AdminClient,
  LogLevel,
  LogSettingsDto,
  SaveLogSettingsDto,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage } from '@/utils/dialogs'
import { useToast } from 'primevue'
import { levelKeys } from './log-format'

/** Audit log retention and the app log level (settings/logs). */
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ saved: [settings: LogSettingsDto] }>()

const { t } = useTranslation('admin-logs')
const toast = useToast()
const adminClient = new AdminClient()

const settings = ref<LogSettingsDto | null>(null)
const form = reactive({ retentionDays: 90, appLogMinimumLevel: LogLevel.Warning })
const isSaving = ref(false)

const levelOptions = computed(() =>
  Object.entries(levelKeys).map(([value, key]) => ({ value: Number(value) as LogLevel, label: t(key) })),
)
const levelLabel = (level: LogLevel | undefined) =>
  level === undefined ? '' : t(levelKeys[level] ?? '')

watch(visible, async (open) => {
  if (!open) return
  try {
    settings.value = await adminClient.admin_GetLogSettings()
    form.retentionDays = settings.value?.retentionDays ?? 90
    form.appLogMinimumLevel = settings.value?.appLogMinimumLevel ?? LogLevel.Warning
  } catch (error) {
    console.error('Failed to load the log settings:', error)
    toast.add({ severity: 'error', summary: t('settings.load-failed'), life: 4000, group: 'notifications' })
    visible.value = false
  }
})

const save = async () => {
  isSaving.value = true
  try {
    const saved = await adminClient.admin_SaveLogSettings(
      new SaveLogSettingsDto({
        retentionDays: form.retentionDays,
        appLogMinimumLevel: form.appLogMinimumLevel,
      }),
    )
    toast.add({ severity: 'success', summary: t('settings.saved'), life: 4000, group: 'notifications' })
    if (saved) emit('saved', saved)
    visible.value = false
  } catch (error) {
    toast.add({
      severity: 'error',
      summary: apiErrorMessage(error, t('settings.save-failed')),
      life: 5000,
      group: 'notifications',
    })
  } finally {
    isSaving.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    :header="t('settings.title')"
    modal
    :style="{ width: '34rem' }"
    :breakpoints="{ '640px': '92vw' }"
  >
    <form class="fields" @submit.prevent="save">
      <div class="field">
        <label for="log-retention">{{ t('settings.retention') }}</label>
        <InputNumber
          v-model="form.retentionDays"
          input-id="log-retention"
          :min="1"
          :max="3650"
          show-buttons
          :disabled="!settings"
        />
        <small class="field-hint">
          {{ t('settings.retention.hint', { days: settings?.defaultRetentionDays ?? 90 }) }}
        </small>
      </div>
      <div class="field">
        <label for="log-level">{{ t('settings.level') }}</label>
        <Select
          v-model="form.appLogMinimumLevel"
          input-id="log-level"
          :options="levelOptions"
          option-label="label"
          option-value="value"
          :disabled="!settings"
        />
        <small class="field-hint">
          {{ t('settings.level.hint', { level: levelLabel(settings?.defaultAppLogMinimumLevel) }) }}
        </small>
      </div>
      <button type="submit" hidden />
    </form>
    <template #footer>
      <Button :label="t('common:cancel')" severity="secondary" text @click="visible = false" />
      <Button
        :label="t('common:save')"
        icon="fa-duotone fa-check"
        :loading="isSaving"
        :disabled="!settings"
        @click="save"
      />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
@use '../../Account/account-shared.scss' as *;
</style>
