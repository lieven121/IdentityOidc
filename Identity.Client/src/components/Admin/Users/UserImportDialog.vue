<script setup lang="ts">
import {
  AdminClient,
  ApiException,
  UserImportPreviewDto,
  UserImportResultDto,
  UserImportRowDto,
} from '@/resources/api-clients/identity-api-client'
import { apiErrorMessage } from '@/utils/dialogs'

/**
 * CSV import of users as a wizard: choose a file, check the validated rows (nothing is created
 * yet), import the valid rows, then the per-row report.
 */
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ imported: [] }>()

const { t } = useTranslation('admin-users')
const adminClient = new AdminClient()

/** Must match UserImportExportService on the server. */
const maxRows = 5000
const maxBytes = 2 * 1024 * 1024

type Step = 'upload' | 'preview' | 'result'
const step = ref<Step>('upload')
const file = ref<File | null>(null)
const sendInvite = ref(true)
const isBusy = ref(false)
const error = ref<string | null>(null)
const preview = ref<UserImportPreviewDto | null>(null)
const result = ref<UserImportResultDto | null>(null)
const onlyErrors = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)

watch(visible, (open) => {
  if (!open) return
  step.value = 'upload'
  file.value = null
  error.value = null
  preview.value = null
  result.value = null
  onlyErrors.value = false
})

const onFileChange = (event: Event) => {
  const input = event.target as HTMLInputElement
  file.value = input.files?.[0] ?? null
  error.value = file.value && file.value.size > maxBytes ? t('import.error.too-large') : null
}

const errorMessage = (e: unknown) =>
  e instanceof ApiException && e.status === 413
    ? t('import.error.too-large')
    : apiErrorMessage(e, t('import.error.failed'))

const upload = () => ({ data: file.value!, fileName: file.value!.name })

const runPreview = async () => {
  if (!file.value || error.value) return
  isBusy.value = true
  error.value = null
  try {
    preview.value = await adminClient.admin_PreviewUserImport(sendInvite.value, upload())
    onlyErrors.value = (preview.value?.invalid ?? 0) > 0
    step.value = 'preview'
  } catch (e) {
    error.value = errorMessage(e)
  } finally {
    isBusy.value = false
  }
}

const runImport = async () => {
  if (!file.value) return
  isBusy.value = true
  error.value = null
  try {
    result.value = await adminClient.admin_ImportUsers(sendInvite.value, upload())
    onlyErrors.value = false
    step.value = 'result'
    emit('imported')
  } catch (e) {
    error.value = errorMessage(e)
  } finally {
    isBusy.value = false
  }
}

const rows = computed<UserImportRowDto[]>(() => {
  const all = (step.value === 'result' ? result.value?.rows : preview.value?.rows) ?? []
  return onlyErrors.value ? all.filter((r) => r.errors?.length || r.warnings?.length) : all
})

const problems = (row: UserImportRowDto) => [
  ...(row.errors ?? []).map((code) =>
    code === 'unknown-role'
      ? t('import.row-error.unknown-role', { roles: (row.unknownRoles ?? []).join(', ') })
      : t(`import.row-error.${code}`),
  ),
  ...(row.warnings ?? []).map((code) => t(`import.row-warning.${code}`)),
]

const outcomeTag = (row: UserImportRowDto) => {
  if (step.value === 'preview')
    return row.errors?.length
      ? { value: t('import.status.invalid'), severity: 'danger' }
      : { value: t('import.status.valid'), severity: 'success' }
  switch (row.outcome) {
    case 'created':
      return row.warnings?.length
        ? { value: t('import.status.created'), severity: 'warn' }
        : { value: t('import.status.created'), severity: 'success' }
    case 'failed':
      return { value: t('import.status.failed'), severity: 'danger' }
    default:
      return { value: t('import.status.skipped'), severity: 'secondary' }
  }
}

/** A CSV with the header and one example row. */
const downloadTemplate = () => {
  const text =
    'email,username,roles,language,send_invite,email_confirmed\r\n' +
    'jane.doe@example.com,jane.doe,User,nl-BE,true,false\r\n'
  const url = URL.createObjectURL(new Blob(['﻿' + text], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = 'users-import-template.csv'
  document.body.appendChild(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    :header="t('import.title')"
    modal
    :style="{ width: '64rem' }"
    :breakpoints="{ '1100px': '90vw', '640px': '96vw' }"
  >
    <ol class="steps" :aria-label="t('import.steps')">
      <li :class="{ active: step === 'upload' }">1. {{ t('import.step.upload') }}</li>
      <li :class="{ active: step === 'preview' }">2. {{ t('import.step.preview') }}</li>
      <li :class="{ active: step === 'result' }">3. {{ t('import.step.result') }}</li>
    </ol>

    <Message v-if="error" severity="error" :closable="false" class="import-error">{{
      error
    }}</Message>

    <!-- 1. Upload -->
    <div v-if="step === 'upload'" class="import-upload">
      <p class="hint">{{ t('import.description', { max: maxRows }) }}</p>
      <ul class="columns">
        <li><code>email</code> {{ t('import.column.email') }}</li>
        <li><code>username</code> {{ t('import.column.username') }}</li>
        <li><code>roles</code> {{ t('import.column.roles') }}</li>
        <li><code>language</code> {{ t('import.column.language') }}</li>
        <li><code>send_invite</code> {{ t('import.column.send-invite') }}</li>
        <li><code>email_confirmed</code> {{ t('import.column.email-confirmed') }}</li>
      </ul>
      <div class="file-row">
        <input
          ref="fileInput"
          type="file"
          accept=".csv,text/csv"
          class="file-input"
          :aria-label="t('import.choose-file')"
          @change="onFileChange"
        />
        <Button
          :label="t('import.choose-file')"
          icon="fa-duotone fa-file-csv"
          severity="secondary"
          outlined
          @click="fileInput?.click()"
        />
        <span class="file-name">{{ file?.name ?? t('import.no-file') }}</span>
        <Button
          :label="t('import.template')"
          icon="fa-duotone fa-download"
          severity="secondary"
          text
          @click="downloadTemplate"
        />
      </div>
      <div class="checkbox-field">
        <Checkbox v-model="sendInvite" input-id="import-send-invite" binary />
        <label for="import-send-invite">{{ t('import.send-invite') }}</label>
      </div>
    </div>

    <!-- 2. Preview and 3. Result -->
    <div v-else class="import-table">
      <div class="summary">
        <template v-if="step === 'preview' && preview">
          <Tag :value="t('import.summary.total', { count: preview.total })" severity="secondary" />
          <Tag :value="t('import.summary.valid', { count: preview.valid })" severity="success" />
          <Tag
            v-if="preview.invalid"
            :value="t('import.summary.invalid', { count: preview.invalid })"
            severity="danger"
          />
        </template>
        <template v-else-if="result">
          <Tag :value="t('import.summary.created', { count: result.created })" severity="success" />
          <Tag
            v-if="result.skipped"
            :value="t('import.summary.skipped', { count: result.skipped })"
            severity="secondary"
          />
          <Tag
            v-if="result.failed"
            :value="t('import.summary.failed', { count: result.failed })"
            severity="danger"
          />
        </template>
        <div class="checkbox-field only-errors">
          <Checkbox v-model="onlyErrors" input-id="import-only-errors" binary />
          <label for="import-only-errors">{{ t('import.only-problems') }}</label>
        </div>
      </div>

      <DataTable
        :value="rows"
        data-key="line"
        size="small"
        scrollable
        scroll-height="24rem"
        :virtual-scroller-options="rows.length > 200 ? { itemSize: 44 } : undefined"
      >
        <template #empty>
          <span class="hint">{{ t('import.no-problems') }}</span>
        </template>
        <Column field="line" :header="t('import.column-header.line')" style="width: 4rem" />
        <Column field="email" :header="t('column.email')" />
        <Column field="username" :header="t('column.username')" />
        <Column :header="t('column.roles')">
          <template #body="{ data }">{{ data.roles?.join(', ') }}</template>
        </Column>
        <Column :header="t('import.column-header.invite')" style="width: 5rem">
          <template #body="{ data }">
            <i
              v-if="data.sendInvite"
              class="fa-duotone fa-paper-plane"
              :aria-label="t('detail.yes')"
            ></i>
          </template>
        </Column>
        <Column :header="t('column.status')">
          <template #body="{ data }">
            <div class="status-cell">
              <Tag v-bind="outcomeTag(data)" />
              <small v-for="problem in problems(data)" :key="problem" class="problem">{{
                problem
              }}</small>
            </div>
          </template>
        </Column>
      </DataTable>
    </div>

    <template #footer>
      <template v-if="step === 'upload'">
        <Button :label="t('common:cancel')" severity="secondary" text @click="visible = false" />
        <Button
          :label="t('import.check')"
          icon="fa-duotone fa-magnifying-glass"
          :disabled="!file || !!error"
          :loading="isBusy"
          @click="runPreview"
        />
      </template>
      <template v-else-if="step === 'preview'">
        <Button :label="t('import.back')" severity="secondary" text @click="step = 'upload'" />
        <Button
          :label="t('import.submit', { count: preview?.valid ?? 0 })"
          icon="fa-duotone fa-file-import"
          severity="success"
          :disabled="!preview?.valid"
          :loading="isBusy"
          @click="runImport"
        />
      </template>
      <Button v-else :label="t('import.close')" @click="visible = false" />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
.steps {
  display: flex;
  gap: 1.25rem;
  flex-wrap: wrap;
  list-style: none;
  margin: 0 0 1rem;
  padding: 0;
  color: var(--p-text-muted-color);
  font-size: 0.9rem;

  .active {
    color: var(--p-primary-color);
    font-weight: 600;
  }
}

.import-error {
  margin-bottom: 1rem;
}

.import-upload {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.columns {
  margin: 0;
  padding-left: 1.25rem;
  font-size: 0.9rem;

  li {
    margin: 0.15rem 0;
  }
}

.file-row {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;
}

.file-input {
  display: none;
}

.file-name {
  color: var(--p-text-muted-color);
  overflow-wrap: anywhere;
}

.checkbox-field {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.hint {
  margin: 0;
  color: var(--p-text-muted-color);
  font-size: 0.9rem;
}

.summary {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
  margin-bottom: 0.75rem;

  .only-errors {
    margin-left: auto;
  }
}

.status-cell {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.2rem;
}

.problem {
  color: var(--p-red-500);
}
</style>
