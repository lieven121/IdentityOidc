<script setup lang="ts">
import {
  AdminClient,
  AppLogEntryDto,
  AppLogFilter,
  LogLevel,
} from '@/resources/api-clients/identity-api-client'
import { downloadFromApi } from '@/utils/download'
import { useConfirmDialog } from '@/utils/dialogs'
import { useToast } from 'primevue'
import LogSettingsDialog from './LogSettingsDialog.vue'
import { formatDateTime, levelKeys, levelSeverity } from './log-format'

/** The server's in-memory log (InMemoryLogStore), newest first, optionally refreshed every 5 s. */
const { t } = useTranslation('admin-logs')
const toast = useToast()
const { confirm } = useConfirmDialog()
const adminClient = new AdminClient()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const minLevel = ref<LogLevel | null>(null)
const categoryFilter = ref('')
const debouncedCategory = refDebounced(categoryFilter, 300)
const capacity = ref<number | null>(null)

const levelOptions = computed(() =>
  Object.entries(levelKeys).map(([value, key]) => ({
    value: Number(value) as LogLevel,
    label: t(key),
  })),
)
const filters = useGridFilters([
  {
    key: 'level',
    label: t('filter.level'),
    icon: 'fad fa-signal',
    model: minLevel,
    empty: null,
    options: levelOptions,
  },
  {
    key: 'logger',
    label: t('column.logger'),
    icon: 'fad fa-folder-tree',
    model: categoryFilter,
    empty: '',
  },
])

const levelLabel = (level: LogLevel | undefined) =>
  level === undefined ? '' : t(levelKeys[level] ?? '', { defaultValue: String(level) })

const currentFilter = (search: string) => ({
  minLevel: minLevel.value ?? undefined,
  category: debouncedCategory.value.trim() || undefined,
  search: search || undefined,
})

const table = useServerTable<AppLogEntryDto>(
  (query) =>
    adminClient.admin_SearchAppLogs(
      new AppLogFilter({
        ...currentFilter(query.search),
        page: query.page,
        pageSize: query.pageSize,
      }),
    ),
  {
    sortField: 'timestamp',
    sortOrder: -1,
    rows: 50,
    rowsPerPageOptions: [50, 100, 200, 500],
    filters: [minLevel, debouncedCategory],
    onError: () => notify('error', t('admin:toast.load-failed')),
  },
)

// Auto-refresh every 5 s (remembered in this browser), paused while a row is open.
const autoRefresh = useLocalStorage('admin-app-logs-auto-refresh', true)
const { pause, resume } = useIntervalFn(
  () => {
    if (!selected.value && !table.isLoading.value) void table.reload()
  },
  5000,
  { immediate: false },
)
watch(autoRefresh, (on) => (on ? resume() : pause()), { immediate: true })

const loadCapacity = async () => {
  try {
    capacity.value = (await adminClient.admin_GetLogSettings())?.appLogCapacity ?? null
  } catch (error) {
    console.error('Failed to load the log settings:', error)
  }
}
onMounted(loadCapacity)

const isExporting = ref(false)
const exportCsv = async () => {
  isExporting.value = true
  try {
    await downloadFromApi(
      '/api/Admin/logs/app/export',
      currentFilter(table.search.value.trim()),
      'app-log.csv',
    )
  } catch (error) {
    console.error('Export failed:', error)
    notify('error', t('export.failed'))
  } finally {
    isExporting.value = false
  }
}

const clearLog = async () => {
  const confirmed = await confirm({
    title: t('clear.title'),
    message: t('clear.message'),
    confirm: { text: t('clear.button'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  try {
    await adminClient.admin_ClearAppLogs()
    notify('success', t('clear.done'))
    await table.reloadFromFirstPage()
  } catch {
    notify('error', t('clear.failed'))
  }
}

const showSettings = ref(false)

// Detail drawer
const selected = ref<AppLogEntryDto | null>(null)
const showDetail = computed({
  get: () => selected.value !== null,
  set: (visible) => {
    if (!visible) selected.value = null
  },
})
</script>

<template>
  <AdminPage
    :title="t('app.title')"
    :description="t('app.description', { count: capacity ?? 2000 })"
    icon="fa-duotone fa-file-lines"
  >
    <template #actions>
      <Button
        :label="t('settings.button')"
        icon="fa-duotone fa-sliders"
        severity="secondary"
        outlined
        @click="showSettings = true"
      />
      <Button
        :label="t('clear.button')"
        icon="fa-duotone fa-trash"
        severity="danger"
        outlined
        @click="clearLog"
      />
    </template>

    <div class="app-logs">
      <GridFilterBar
        v-model:search="table.search.value"
        :search-placeholder="t('filter.app-search')"
        :active-count="filters.activeCount.value"
        :chips="filters.chips.value"
        :tokens="filters.searchTokens.value"
        @clear="filters.clear"
        @clear-chip="filters.clearChip"
        @apply-token="filters.applyToken"
      >
        <GridFilterField :label="t('filter.level')" icon="fad fa-signal">
          <Select
            v-model="minLevel"
            :options="levelOptions"
            option-label="label"
            option-value="value"
            show-clear
            :placeholder="t('filter.any')"
          />
        </GridFilterField>
        <GridFilterField :label="t('column.logger')" icon="fad fa-folder-tree">
          <InputText v-model="categoryFilter" :placeholder="t('filter.logger')" />
        </GridFilterField>
        <template #actions>
          <div class="auto-refresh">
            <ToggleSwitch v-model="autoRefresh" input-id="app-log-auto-refresh" />
            <label for="app-log-auto-refresh">{{ t('auto-refresh') }}</label>
          </div>
          <Button
            v-tooltip.top="t('admin:action.refresh')"
            icon="fa-duotone fa-arrows-rotate"
            text
            severity="secondary"
            :aria-label="t('admin:action.refresh')"
            :loading="table.isLoading.value"
            @click="table.reload()"
          />
          <Button
            :label="t('admin:action.export-csv')"
            icon="fa-duotone fa-file-csv"
            severity="secondary"
            outlined
            :loading="isExporting"
            @click="exportCsv"
          />
        </template>
      </GridFilterBar>

      <DataTable
        v-bind="table.tableProps.value"
        :sort-field="undefined"
        data-key="id"
        size="small"
        selection-mode="single"
        :meta-key-selection="false"
        class="log-table compact-table"
        scrollable
        @page="table.onPage"
        @row-select="selected = $event.data"
      >
        <template #empty>
          <div class="empty-state">
            <i class="fa-duotone fa-file-lines"></i>
            <p>{{ t('admin:table.empty') }}</p>
          </div>
        </template>
        <Column field="timestamp" :header="t('column.time')" class="nowrap">
          <template #body="{ data }">{{ formatDateTime(data.timestamp) }}</template>
        </Column>
        <Column field="level" :header="t('column.level')">
          <template #body="{ data }">
            <Tag :value="levelLabel(data.level)" :severity="levelSeverity(data.level)" />
          </template>
        </Column>
        <Column field="category" :header="t('column.logger')">
          <template #body="{ data }">
            <span class="truncate" :title="data.category">{{ data.category }}</span>
          </template>
        </Column>
        <Column field="message" :header="t('column.message')">
          <template #body="{ data }">
            <span class="truncate message" :title="data.message">
              <i
                v-if="data.exception"
                class="fa-duotone fa-bug"
                :aria-label="t('detail.exception')"
              ></i>
              {{ data.message }}
            </span>
          </template>
        </Column>
      </DataTable>
    </div>

    <Drawer
      v-model:visible="showDetail"
      position="right"
      :header="t('detail.app-title')"
      class="log-detail-drawer"
    >
      <template v-if="selected">
        <dl class="detail-list">
          <dt>{{ t('column.time') }}</dt>
          <dd>{{ formatDateTime(selected.timestamp) }}</dd>
          <dt>{{ t('column.level') }}</dt>
          <dd>{{ levelLabel(selected.level) }}</dd>
          <dt>{{ t('column.logger') }}</dt>
          <dd class="mono">{{ selected.category }}</dd>
          <template v-if="selected.eventId || selected.eventName">
            <dt>{{ t('detail.event-id') }}</dt>
            <dd class="mono">{{ selected.eventId }} {{ selected.eventName }}</dd>
          </template>
          <template v-if="selected.traceId">
            <dt>{{ t('detail.trace-id') }}</dt>
            <dd class="mono">{{ selected.traceId }}</dd>
          </template>
          <dt>{{ t('column.message') }}</dt>
          <dd>{{ selected.message }}</dd>
        </dl>
        <template v-if="selected.exception">
          <h4>{{ t('detail.exception') }}</h4>
          <pre class="exception">{{ selected.exception }}</pre>
        </template>
      </template>
    </Drawer>
    <LogSettingsDialog v-model:visible="showSettings" @saved="table.reload()" />
  </AdminPage>
</template>

<style lang="scss" scoped>
@use '../../Account/account-shared.scss' as *;
@use './log-shared.scss' as *;
@use '../Shared/admin-table.scss' as *;

.app-logs {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.auto-refresh {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.9rem;
}

.log-table .truncate.message {
  max-width: 48rem;

  i {
    color: var(--p-red-500);
    margin-right: 0.25rem;
  }
}
</style>
