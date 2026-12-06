import i18next from 'i18next'
import { useConfigStore } from '@/stores/config'

type QueryValue = string | number | boolean | Date | null | undefined
export type DownloadQuery = Record<string, QueryValue | QueryValue[]>

/** The query string for an API GET: arrays repeat the key, dates are ISO, empty values are left out. */
export function toQueryString(query: DownloadQuery): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    for (const item of Array.isArray(value) ? value : [value]) {
      if (item === null || item === undefined || item === '') continue
      params.append(key, item instanceof Date ? item.toISOString() : String(item))
    }
  }
  const text = params.toString()
  return text ? `?${text}` : ''
}

/**
 * Downloads a file from the API (e.g. a CSV export) with the session cookie and saves it under
 * the name the server sends (Content-Disposition). Throws when the response is not OK.
 * `path` is relative to the API root, e.g. "/api/Admin/logs/audit/export".
 */
export async function downloadFromApi(
  path: string,
  query: DownloadQuery = {},
  fallbackName = 'export',
) {
  const configStore = useConfigStore()
  const baseUrl = configStore.transformBaseUrl(configStore.config.apiUrl)
  const response = await fetch(`${baseUrl}${path}${toQueryString(query)}`, {
    credentials: 'include',
    headers: i18next.language ? { 'Accept-Language': i18next.language } : {},
  })
  if (!response.ok) throw new Error(`Download failed: ${response.status}`)

  const disposition = response.headers.get('Content-Disposition') ?? ''
  const name =
    /filename\*=UTF-8''([^;]+)/i.exec(disposition)?.[1] ??
    /filename="?([^";]+)"?/i.exec(disposition)?.[1] ??
    fallbackName

  const url = URL.createObjectURL(await response.blob())
  try {
    const link = document.createElement('a')
    link.href = url
    link.download = decodeURIComponent(name)
    document.body.appendChild(link)
    link.click()
    link.remove()
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }
}
