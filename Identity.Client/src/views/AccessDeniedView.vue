<script setup lang="ts">
import { IdentityClient } from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'

// Shown when /connect/authorize refuses a sign-in to an application. The server redirects here
// with ?reason=<code>&app=<client id>&returnUrl=<the authorize request>
// (EndPoints/OpenIdConnect/AccessDeniedReasons.cs). Each reason has the keys title.{reason} and
// text.{reason} in access.json.
const reasons = [
  'missing-role',
  'deactivated',
  'scope-blocked',
  'locked-out',
  'unknown-client',
  'invalid-client',
] as const
type Reason = (typeof reasons)[number]

const route = useRoute()
const router = useRouter()
const { t } = useTranslation('access')
const identityClient = new IdentityClient()

// Bound, not a static src: the branding images are supplied at deploy time.
const logo = '/images/logo.svg'

const firstQueryValue = (value: unknown) =>
  (Array.isArray(value) ? value[0] : value)?.toString() || undefined

const reason = computed<Reason | undefined>(() => {
  const value = firstQueryValue(route.query.reason)
  return reasons.find((r) => r === value)
})
const clientId = computed(() => firstQueryValue(route.query.app))

// Only an authorize request on this site may be resumed after signing in again.
const returnUrl = computed(() => {
  const value = firstQueryValue(route.query.returnUrl)
  if (!value) return undefined
  try {
    const target = new URL(value, window.location.origin)
    if (target.origin !== window.location.origin) return undefined
    if (!target.pathname.endsWith('/connect/authorize')) return undefined
    return target.pathname + target.search
  } catch {
    return undefined
  }
})

// The name and address come from the server; the client id in the URL is never shown as is.
const appName = ref<string>()
const appUrl = ref<string>()
watch(
  clientId,
  async (id) => {
    appName.value = undefined
    appUrl.value = undefined
    if (!id || reason.value === 'unknown-client') return
    try {
      const info = await identityClient.applicationInfo(id)
      appName.value = info?.displayName
      appUrl.value = info?.url ?? undefined
    } catch {
      // Unknown application: keep the generic wording.
    }
  },
  { immediate: true },
)

const app = computed(() => appName.value ?? t('app.fallback'))
const message = computed(() => {
  const key = reason.value ?? 'fallback'
  return { title: t(`title.${key}`), text: t(`text.${key}`, { app: app.value }) }
})

const isClientProblem = computed(
  () => reason.value === 'unknown-client' || reason.value === 'invalid-client',
)
// A deactivated user's session is already ended, so this is a plain sign-in.
const switchLabel = computed(() =>
  reason.value === 'deactivated' ? t('action.sign-in') : t('action.switch-account'),
)

const busy = ref(false)
async function signInWithAnotherAccount() {
  busy.value = true
  try {
    await identityClient.logout()
  } catch {
    // Not signed in any more.
  }
  busy.value = false
  await router.push({
    name: RouteNames.Login,
    query: returnUrl.value ? { ReturnUrl: returnUrl.value } : {},
  })
}

const backToApplication = () => {
  if (appUrl.value) window.location.href = appUrl.value
}
const goHome = () => router.push({ name: RouteNames.Root })
</script>

<template>
  <div class="access-view">
    <div class="access-background"></div>
    <div class="access-wrapper">
      <Card class="access-card">
        <template #content>
          <div class="language-row"><LanguageSwitcher /></div>
          <div class="logo-wrapper"><img class="logo" :src="logo" :alt="t('common:logo')" /></div>
          <i class="access-icon fa-duotone fa-shield-xmark" aria-hidden="true"></i>
          <h2>{{ message.title }}</h2>
          <p class="access-text">{{ message.text }}</p>
          <p class="access-hint">{{ t('hint.contact-admin') }}</p>

          <div class="buttons">
            <Button
              v-if="appUrl"
              :label="t('action.back-to-app', { app })"
              severity="secondary"
              outlined
              @click="backToApplication"
            />
            <Button
              v-if="!isClientProblem"
              :label="switchLabel"
              :loading="busy"
              @click="signInWithAnotherAccount"
            />
            <Button v-else :label="t('action.go-home')" @click="goHome" />
          </div>
        </template>
      </Card>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.access-view {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  height: 100%;
  min-height: 0;

  .access-background,
  .access-wrapper {
    grid-row: 1;
    grid-column: 1;
  }

  .access-background {
    background-image: url('/images/bg.jpg');
    background-repeat: no-repeat;
    background-size: cover;
    background-position: right;
    background-position-x: 80%;
  }

  .access-wrapper {
    padding: 1rem;
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    grid-template-rows: 15dvh auto 1fr;
    place-items: center;

    @media (max-width: 1200px) {
      grid-template-rows: 10dvh auto 1fr;
    }
  }
}

.access-card {
  width: 100%;
  grid-row: 2;
  max-width: 30rem;

  :deep(.p-card-body) {
    display: flex;
    flex-direction: column;
    align-items: center;
    text-align: center;
  }

  .language-row {
    align-self: flex-end;
  }

  .logo-wrapper {
    display: flex;

    .logo {
      max-width: 80%;
      margin: 1rem auto;
    }
  }

  .access-icon {
    font-size: 2.5rem;
    color: var(--p-red-500);
  }

  h2 {
    margin: 0.75rem 0 0.25rem;
  }

  .access-text {
    margin: 0 0 0.5rem;
  }

  .access-hint {
    margin: 0 0 1.5rem;
    color: var(--p-text-muted-color);
    font-size: 0.875rem;
  }

  .buttons {
    width: 100%;
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;

    & > * {
      flex: 1;
    }
  }
}
</style>
