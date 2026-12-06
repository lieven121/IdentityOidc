import { BrandingClient, PublicBrandingDto } from '@/resources/api-clients/identity-api-client'
import { currentLanguage } from '@/plugins/i18n'
import { defaultPrimaryPalette } from '@/utils/primevue'
import { palette, updatePrimaryPalette } from '@primevue/themes'
import { defineStore } from 'pinia'

/** The logo and favicon shipped with the deployment (public/images), used until one is uploaded. */
export const defaultLogoUrl = '/images/logo.svg'
export const defaultFaviconUrl = '/images/favicon.ico'
const defaultProductName = 'Identity'

/**
 * The company branding (admin center, Settings > Branding), from the anonymous /api/branding.
 * Loaded once at start (main.ts) and applied to the whole app: PrimeVue primary colour, document
 * title and favicon. Components read the logo, product name, sign-in text and support address
 * from here (components/Common/BrandLogo.vue shows the logo with a fallback).
 */
export const useBrandingStore = defineStore('branding', () => {
  const branding = ref<PublicBrandingDto | null>(null)

  const productName = computed(() => branding.value?.productName || defaultProductName)
  const logoUrl = computed(() => branding.value?.logoUrl || defaultLogoUrl)
  const hasCustomLogo = computed(() => !!branding.value?.logoUrl)
  const primaryColor = computed(() => branding.value?.primaryColor || null)
  const supportUrl = computed(() => branding.value?.supportUrl || null)
  /** The sign-in page text in the UI language, if any. */
  const signInText = computed(() => branding.value?.signInTexts?.[currentLanguage.value] || null)

  /** Loads the branding and applies it. Never throws: without it the built-in look stays. */
  async function load() {
    try {
      branding.value = await new BrandingClient().getBranding()
    } catch (error) {
      console.error('Failed to load the branding:', error)
    }
    apply()
  }

  /** Applies the colour, title and favicon; also used by the admin page after saving. */
  function apply() {
    applyPrimaryColor(primaryColor.value)
    document.title = productName.value
    setFavicon(branding.value?.faviconUrl || defaultFaviconUrl)
  }

  return {
    branding: readonly(branding),
    productName,
    logoUrl,
    hasCustomLogo,
    primaryColor,
    supportUrl,
    signInText,
    load,
    apply,
  }
})

/** Sets the PrimeVue primary palette from one colour ("#rrggbb"), or back to the built-in blue. */
export function applyPrimaryColor(color: string | null) {
  updatePrimaryPalette(
    color && /^#[0-9a-f]{6}$/i.test(color) ? palette(color) : defaultPrimaryPalette,
  )
}

function setFavicon(href: string) {
  let link = document.querySelector<HTMLLinkElement>('link[rel~="icon"]')
  if (!link) {
    link = document.createElement('link')
    link.rel = 'icon'
    document.head.appendChild(link)
  }
  if (link.getAttribute('href') !== href) link.href = href
}
