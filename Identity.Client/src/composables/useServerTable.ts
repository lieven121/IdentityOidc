import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'
import type { WatchSource } from 'vue'

/** What a server-side table asks the API for. Page is zero-based. */
export interface ServerTableQuery {
  page: number
  pageSize: number
  /** The DataTable column field that is sorted on. */
  sortField: string
  sortDescending: boolean
  /** The trimmed search text ('' when empty). */
  search: string
}

/** A page of results, as the generated ResultPageOf... classes. */
export interface ServerTablePage<T> {
  items?: T[] | null
  totalCount?: number
}

export interface ServerTableOptions {
  /** Initial sort column (DataTable field) and direction. */
  sortField: string
  sortOrder?: 1 | -1
  /** Initial page size. */
  rows?: number
  rowsPerPageOptions?: number[]
  /** Other filters: a change reloads from the first page (watched deeply). */
  filters?: WatchSource | WatchSource[]
  /** The search text to start with (e.g. from the route query). */
  initialSearch?: string
  /** Debounce of the search text, in ms. */
  debounce?: number
  /** Load on mount (default true). */
  immediate?: boolean
  /** Called when loading fails (e.g. a toast). The previous rows stay. */
  onError?: (error: unknown) => void
}

/**
 * Lazy DataTable state: paging, sorting, a debounced search and filters, with out-of-order
 * responses ignored. Bind it with `v-bind="table.tableProps.value" @page="table.onPage"
 * @sort="table.onSort"` and use `table.search` as the search v-model.
 */
export function useServerTable<T>(
  load: (query: ServerTableQuery) => Promise<ServerTablePage<T> | null | undefined>,
  options: ServerTableOptions,
) {
  const items = ref<T[]>([]) as Ref<T[]>
  const totalRecords = ref(0)
  const isLoading = ref(false)
  const search = ref(options.initialSearch ?? '')
  const page = ref(0)
  const rows = ref(options.rows ?? 10)
  const sortField = ref(options.sortField)
  const sortOrder = ref<1 | -1>(options.sortOrder ?? 1)
  const rowsPerPageOptions = options.rowsPerPageOptions ?? [10, 20, 50, 100]

  const query = (): ServerTableQuery => ({
    page: page.value,
    pageSize: rows.value,
    sortField: sortField.value,
    sortDescending: sortOrder.value === -1,
    search: search.value.trim(),
  })

  let loadId = 0
  const reload = async () => {
    const id = ++loadId
    isLoading.value = true
    try {
      const result = await load(query())
      if (id !== loadId) return
      items.value = result?.items ?? []
      totalRecords.value = result?.totalCount ?? 0
    } catch (error) {
      if (id !== loadId) return
      console.error('Failed to load the table:', error)
      options.onError?.(error)
    } finally {
      if (id === loadId) isLoading.value = false
    }
  }

  const reloadFromFirstPage = () => {
    page.value = 0
    return reload()
  }

  const onPage = (event: DataTablePageEvent) => {
    page.value = event.page
    rows.value = event.rows
    void reload()
  }

  const onSort = (event: DataTableSortEvent) => {
    sortField.value = typeof event.sortField === 'string' ? event.sortField : options.sortField
    sortOrder.value = event.sortOrder === -1 ? -1 : 1
    page.value = 0
    void reload()
  }

  watchDebounced(search, reloadFromFirstPage, { debounce: options.debounce ?? 300 })
  if (options.filters) watch(options.filters, reloadFromFirstPage, { deep: true })
  if (options.immediate !== false) onMounted(reload)

  /** The DataTable props for lazy mode. */
  const tableProps = computed(() => ({
    value: items.value,
    lazy: true,
    paginator: true,
    first: page.value * rows.value,
    rows: rows.value,
    totalRecords: totalRecords.value,
    rowsPerPageOptions,
    loading: isLoading.value,
    sortField: sortField.value,
    sortOrder: sortOrder.value,
  }))

  return {
    items,
    totalRecords,
    isLoading,
    search,
    page,
    rows,
    sortField,
    sortOrder,
    tableProps,
    onPage,
    onSort,
    reload,
    reloadFromFirstPage,
    query,
  }
}
