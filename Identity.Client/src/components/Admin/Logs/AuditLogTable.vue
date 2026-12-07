<script setup lang="ts">
import {
  AdminClient,
  AuditCategory,
  AuditEventInfo,
  AuditLogEntryDto,
  AuditLogFilter,
  AuditLogSortField,
} from '@/resources/api-clients/identity-api-client'
import { downloadFromApi } from '@/utils/download'
import { RouteNames } from '@/router/routes'
import { useToast } from 'primevue'
import { categoryKeys, eventKey, formatDateTime } from './log-format'

/**
 * The persisted audit log as a server-side table with filters, CSV export and a detail drawer.
 * Used by SignInLogs and AuditLogs; pass `userId` to show one user's events.
 */
const props = withDefaults(
  defineProps<{
    /** The categories this table shows (and can filter on). */
    categories: AuditCategory[]
    variant?: 'sign-in' | 'audit'
    /** Only this user's events (e.g. a user's sign-in history). */
    userId?: string
  }>(),
  { variant: 'audit', userId: undefined },
)

const { t } = useTranslation('admin-logs')
const toast = useToast()
const adminClient = new AdminClient()

// Filters
const dateRange = ref<(Date | null)[] | null>(null)
const selectedCategories = ref<AuditCategory[]>([])
const selectedEvents = ref<string[]>([])
const result = ref<'all' | 'success' | 'failure'>('all')
const userFilter = ref('')
const clientFilter = ref('')
const ipFilter = ref('')

const textFilters = computed(() => [userFilter.value, clientFilter.value, ipFilter.value])
const debouncedText = refDebounced(textFilters, 300)

const events = ref<AuditEventInfo[]>([])
const eventOptions = computed(() =>
  events.value
    .filter((e) => e.category !== undefined && props.categories.includes(e.category))
    .filter(
      (e) =>
        selectedCategories.value.length === 0 || selectedCategories.value.includes(e.category!),
    )
    .map((e) => ({ value: e.name, label: t(eventKey(e.name), { defaultValue: e.name }) })),
)
const categoryOptions = computed(() =>
  props.categories.map((c) => ({ value: c, label: t(categoryKeys[c]) })),
)
const resultOptions = computed(() => [
  { value: 'all', label: t('filter.result.all') },
  { value: 'success', label: t('filter.result.success') },
  { value: 'failure', label: t('filter.result.failure') },
])

const sortFields: Record<string, AuditLogSortField> = {
  timestamp: AuditLogSortField.Timestamp,
  eventName: AuditLogSortField.EventName,
  category: AuditLogSortField.Category,
  success: AuditLogSortField.Success,
  userEmail: AuditLogSortField.UserEmail,
  clientId: AuditLogSortField.ClientId,
  ipAddress: AuditLogSortField.IpAddress,
}

/** The filter without paging: for the search and the export. */
const currentFilter = (search: string) => {
  const [from, to] = dateRange.value ?? []
  // The end date is inclusive: up to the end of that day.
  const until = to ? new Date(to.getFullYear(), to.getMonth(), to.getDate() + 1) : undefined
  return {
    from: from ?? undefined,
    to: until,
    categories: selectedCategories.value.length ? selectedCategories.value : props.categories,
    events: selectedEvents.value.length ? selectedEvents.value : undefined,
    success: result.value === 'all' ? undefined : result.value === 'success',
    userId: props.userId,
    user: userFilter.value.trim() || undefined,
    clientId: clientFilter.value.trim() || undefined,
    ipAddress: ipFilter.value.trim() || undefined,
    search: search || undefined,
  }
}

const table = useServerTable<AuditLogEntryDto>(
  (query) =>
    adminClient.admin_SearchAuditLogs(
      new AuditLogFilter({
        ...currentFilter(query.search),
        page: query.page,
        pageSize: query.pageSize,
        sortBy: sortFields[query.sortField] ?? AuditLogSortField.Timestamp,
        sortDescending: query.sortDescending,
      }),
    ),
  {
    sortField: 'timestamp',
    sortOrder: -1,
    rows: 25,
    rowsPerPageOptions: [25, 50, 100, 200],
    filters: [dateRange, selectedCategories, selectedEvents, result, debouncedText],
    onError: () => notify('error', t('admin:toast.load-failed')),
  },
)

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const formatDate = (date: Date | null | undefined) => (date ? date.toLocaleDateString() : '…')

const filters = useGridFilters([
  {
    key: 'date',
    label: t('filter.date-range'),
    icon: 'fad fa-calendar',
    model: dateRange,
    empty: null,
    token: false,
    format: (range: (Date | null)[] | null) =>
      range?.[1] && range[1] !== range[0]
        ? `${formatDate(range[0])} – ${formatDate(range[1])}`
        : formatDate(range?.[0]),
  },
  ...(props.variant === 'audit'
    ? [
        {
          key: 'category',
          label: t('filter.category'),
          icon: 'fad fa-folder',
          model: selectedCategories,
          empty: [],
          options: categoryOptions,
        },
      ]
    : []),
  {
    key: 'event',
    label: t('filter.event'),
    icon: 'fad fa-bolt',
    model: selectedEvents,
    empty: [],
    options: eventOptions,
  },
  {
    key: 'result',
    label: t('column.result'),
    icon: 'fad fa-circle-check',
    model: result,
    empty: 'all',
    options: () => resultOptions.value.filter((o) => o.value !== 'all'),
  },
  ...(props.userId
    ? []
    : [
        { key: 'user', label: t('column.user'), icon: 'fad fa-user', model: userFilter, empty: '' },
      ]),
  {
    key: 'app',
    label: t('filter.client'),
    icon: 'fad fa-box',
    model: clientFilter,
    empty: '',
  },
  { key: 'ip', label: t('filter.ip'), icon: 'fad fa-network-wired', model: ipFilter, empty: '' },
])

onMounted(async () => {
  try {
    events.value = (await adminClient.admin_GetAuditEvents()) ?? []
  } catch (error) {
    console.error('Failed to load the audit events:', error)
  }
})

// Export (same filter, current sort)
const isExporting = ref(false)
const exportCsv = async () => {
  isExporting.value = true
  try {
    const query = table.query()
    await downloadFromApi(
      '/api/Admin/logs/audit/export',
      {
        ...currentFilter(query.search),
        sortBy: sortFields[query.sortField] ?? AuditLogSortField.Timestamp,
        sortDescending: query.sortDescending,
      },
      'audit-log.csv',
    )
  } catch (error) {
    console.error('Export failed:', error)
    notify('error', t('export.failed'))
  } finally {
    isExporting.value = false
  }
}

// Detail drawer
const selected = ref<AuditLogEntryDto | null>(null)
const showDetail = computed({
  get: () => selected.value !== null,
  set: (visible) => {
    if (!visible) selected.value = null
  },
})

const eventLabel = (name: string) => t(eventKey(name), { defaultValue: name })
const actorLabel = (entry: AuditLogEntryDto) =>
  entry.actorEmail ?? entry.actorUserId ?? entry.actorClientId ?? ''

const detailRows = computed(() => {
  const e = selected.value
  if (!e) return []
  return [
    { label: t('column.time'), value: formatDateTime(e.timestamp) },
    { label: t('column.event'), value: eventLabel(e.eventName) },
    { label: t('detail.event-id'), value: `${e.eventId} (${e.eventName})` },
    {
      label: t('column.category'),
      value: e.category === undefined ? '' : t(categoryKeys[e.category]),
    },
    { label: t('column.result'), value: e.success ? t('result.success') : t('result.failure') },
    { label: t('column.user'), value: e.userEmail },
    { label: t('detail.user-id'), value: e.userId, mono: true },
    { label: t('column.actor'), value: e.actorEmail ?? e.actorUserId },
    { label: t('detail.actor-client'), value: e.actorClientId },
    { label: t('column.application'), value: e.clientId },
    { label: t('column.ip'), value: e.ipAddress, mono: true },
    { label: t('column.user-agent'), value: e.userAgent },
    { label: t('column.detail'), value: e.detail },
  ].filter((row) => !!row.value)
})

defineExpose({ reload: table.reload })
</script>

<template>
  <div class="audit-log-table">
    <GridFilterBar
      v-model:search="table.search.value"
      :search-placeholder="t('filter.search')"
      :active-count="filters.activeCount.value"
      :chips="filters.chips.value"
      :tokens="filters.searchTokens.value"
      @clear="filters.clear"
      @clear-chip="filters.clearChip"
      @apply-token="filters.applyToken"
    >
      <GridFilterField :label="t('filter.date-range')" icon="fad fa-calendar">
        <DatePicker
          v-model="dateRange"
          selection-mode="range"
          :manual-input="false"
          show-button-bar
          show-icon
          icon-display="input"
          :placeholder="t('filter.date-range')"
        />
      </GridFilterField>
      <GridFilterField
        v-if="variant === 'audit'"
        :label="t('filter.category')"
        icon="fad fa-folder"
      >
        <MultiSelect
          v-model="selectedCategories"
          :options="categoryOptions"
          option-label="label"
          option-value="value"
          display="chip"
          :placeholder="t('filter.any')"
        />
      </GridFilterField>
      <GridFilterField :label="t('filter.event')" icon="fad fa-bolt">
        <MultiSelect
          v-model="selectedEvents"
          :options="eventOptions"
          option-label="label"
          option-value="value"
          filter
          :max-selected-labels="2"
          :placeholder="t('filter.any')"
        />
      </GridFilterField>
      <GridFilterField :label="t('column.result')" icon="fad fa-circle-check">
        <SelectButton
          v-model="result"
          :options="resultOptions"
          option-label="label"
          option-value="value"
          :allow-empty="false"
        />
      </GridFilterField>
      <GridFilterField v-if="!userId" :label="t('column.user')" icon="fad fa-user">
        <InputText v-model="userFilter" :placeholder="t('filter.user')" />
      </GridFilterField>
      <GridFilterField :label="t('filter.client')" icon="fad fa-box">
        <InputText v-model="clientFilter" />
      </GridFilterField>
      <GridFilterField :label="t('filter.ip')" icon="fad fa-network-wired">
        <InputText v-model="ipFilter" />
      </GridFilterField>
      <template #actions>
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
      data-key="id"
      size="small"
      selection-mode="single"
      :meta-key-selection="false"
      class="log-table compact-table"
      scrollable
      @page="table.onPage"
      @sort="table.onSort"
      @row-select="selected = $event.data"
    >
      <template #empty>
        <div class="empty-state">
          <i class="fa-duotone fa-magnifying-glass"></i>
          <p>{{ t('admin:table.empty') }}</p>
        </div>
      </template>
      <Column field="timestamp" :header="t('column.time')" sortable class="nowrap">
        <template #body="{ data }">{{ formatDateTime(data.timestamp) }}</template>
      </Column>
      <Column field="success" :header="t('column.result')" sortable>
        <template #body="{ data }">
          <Tag
            :value="data.success ? t('result.success') : t('result.failure')"
            :severity="data.success ? 'success' : 'danger'"
            :icon="data.success ? 'fa-duotone fa-check' : 'fa-duotone fa-xmark'"
          />
        </template>
      </Column>
      <Column field="eventName" :header="t('column.event')" sortable>
        <template #body="{ data }">{{ eventLabel(data.eventName) }}</template>
      </Column>
      <Column v-if="variant === 'audit'" field="category" :header="t('column.category')" sortable>
        <template #body="{ data }">
          <Tag :value="t(categoryKeys[data.category as AuditCategory])" severity="secondary" />
        </template>
      </Column>
      <Column v-if="variant === 'audit'" :header="t('column.actor')">
        <template #body="{ data }">{{ actorLabel(data) }}</template>
      </Column>
      <Column v-if="!userId" field="userEmail" :header="t('column.user')" sortable>
        <template #body="{ data }">{{ data.userEmail ?? data.userId }}</template>
      </Column>
      <Column field="clientId" :header="t('column.application')" sortable />
      <Column field="ipAddress" :header="t('column.ip')" sortable class="nowrap" />
      <Column v-if="variant === 'sign-in'" field="userAgent" :header="t('column.user-agent')">
        <template #body="{ data }">
          <span class="truncate" :title="data.userAgent">{{ data.userAgent }}</span>
        </template>
      </Column>
      <Column v-else field="detail" :header="t('column.detail')">
        <template #body="{ data }">
          <span class="truncate" :title="data.detail">{{ data.detail }}</span>
        </template>
      </Column>
    </DataTable>

    <Drawer
      v-model:visible="showDetail"
      position="right"
      :header="t('detail.title')"
      class="log-detail-drawer"
    >
      <dl v-if="selected" class="detail-list">
        <template v-for="row in detailRows" :key="row.label">
          <dt>{{ row.label }}</dt>
          <dd :class="{ mono: row.mono }">{{ row.value }}</dd>
        </template>
      </dl>
      <Button
        v-if="selected?.userId && !userId"
        as="router-link"
        :to="{
          name: RouteNames.AdminUsers,
          query: { search: selected.userEmail ?? selected.userId },
        }"
        :label="t('detail.open-user')"
        icon="fa-duotone fa-user"
        text
      />
    </Drawer>
  </div>
</template>

<style lang="scss" scoped>
@use '../../Account/account-shared.scss' as *;
@use './log-shared.scss' as *;
@use '../Shared/admin-table.scss' as *;

.audit-log-table {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}
</style>
