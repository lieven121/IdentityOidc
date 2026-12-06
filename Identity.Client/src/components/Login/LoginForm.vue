<script setup lang="ts">
import { startAuthentication, browserSupportsWebAuthn } from '@simplewebauthn/browser'
import type { ExternalLoginProvider } from './ExternalLoginProvider'
import {
  ApiException,
  IdentityClient,
  LoginRequest,
  PasskeyCredentialDto,
} from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'
import { followReturnUrl } from '@/utils/safe-redirect'
import { useBrandingStore } from '@/stores/branding'

const props = withDefaults(
  defineProps<{
    position?: 'left' | 'center' | 'right'

    logo?: string
    showPasswordDefault?: boolean

    supportPasskeySignIn?: boolean
    externalProviders?: ExternalLoginProvider[]
  }>(),
  {
    position: 'left',

    showPasswordDefault: true,

    supportPasskeySignIn: false,
    externalProviders: () => [],
  },
)

const router = useRouter()
const { t } = useTranslation('login')
// Logo, sign-in text and support link of the company branding.
const branding = useBrandingStore()

const identityClient = new IdentityClient()

const internalLoading = ref(false)
const loading = computed(() => {
  if (loggingIn.value) return true

  return internalLoading.value
})

const username = ref('')
const usernameDisabled = computed(() => {
  if (loading.value) return true
})
const usernameError = ref(false)

const showPassword = ref(props.showPasswordDefault)
const password = ref('')
const passwordError = ref(false)

const showOtp = ref(false)
const otp = ref('')
const otpError = ref(false)
watch(otp, (val) => {
  if (val.length == 6) {
    login()
  }
})

const loggingIn = ref(false)

// Why the last sign-in failed. deactivated and locked-out come as 403 { errors: [code] }, and only
// once the password or passkey has been verified.
type LoginError = 'invalid' | 'deactivated' | 'locked-out'
const loginError = ref<LoginError | null>(null)
function refusalCode(error: unknown): LoginError | null {
  if (!(error instanceof ApiException) || error.status !== 403) return null
  try {
    const errors: unknown = JSON.parse(error.response)?.errors
    if (Array.isArray(errors)) {
      if (errors.includes('deactivated')) return 'deactivated'
      if (errors.includes('locked-out')) return 'locked-out'
    }
  } catch {
    // not an error list
  }
  return null
}

function triggerPassword() {
  if (username.value.length > 0) {
    if (!showPassword.value) {
      showPassword.value = true
      setTimeout(() => {
        document.getElementById('PasswordInput')?.focus()
      }, 100)
    }
  }
}

async function login() {
  try {
    loggingIn.value = true

    if (!showPassword.value) {
      showPassword.value = true
      setTimeout(() => {
        document.getElementById('PasswordInput')?.focus()
      }, 100)
      if (password.value == '') return
    }

    //try to login

    if (username.value.length < 3) {
      usernameError.value = true
      passwordError.value = true
      return
    }

    loginError.value = null
    try {
      await identityClient.login(
        new LoginRequest({
          email: username.value,
          password: password.value,
          twoFactorCode: otp.value,
        }),
      )
      loginSuccesful()
    } catch (error) {
      if (error instanceof ApiException) {
        console.error(error)
        const refused = refusalCode(error)
        if (refused) {
          loginError.value = refused
          return
        }
        if (error.status == 401) {
          loginError.value = 'invalid'
          usernameError.value = true
          passwordError.value = true
          otpError.value = true
          return
        }
        if (error.status == 202) {
          showOtpInput()
        }
      }
    }

    // if (true && !showOtp.value) {
    //   showOtp.value = true
    //   setTimeout(() => {
    //     const otpInput = document.getElementById('OtpInput')
    //     const firstInput = otpInput?.querySelector('input')
    //     if (firstInput) {
    //       firstInput.focus()
    //     }
    //   }, 100)
    //   if (otp.value == '') return
    // }

    // console.log('Logging in with name:', username.value)
  } catch (error) {
    console.error(error)
  } finally {
    loggingIn.value = false
  }
}

function showOtpInput() {
  showOtp.value = true
  setTimeout(() => {
    const otpInput = document.getElementById('OtpInput')
    const firstInput = otpInput?.querySelector('input')
    if (firstInput) {
      firstInput.focus()
    }
  }, 100)
}

const passkeyError = ref(false)

async function loginWithPasskey() {
  try {
    loggingIn.value = true
    passkeyError.value = false
    loginError.value = null
    if (!browserSupportsWebAuthn()) {
      console.log('WebAuthn not supported')
      return
    }

    // Usernameless: the browser lists the passkeys it has for this site.
    const options = await identityClient.passkeyRequestOptions()
    if (!options?.optionsJson) return

    const credential = await startAuthentication({ optionsJSON: JSON.parse(options.optionsJson) })
    await identityClient.passkeyLogin(
      new PasskeyCredentialDto({
        credentialJson: JSON.stringify(credential),
      }),
    )
    loginSuccesful()
  } catch (error) {
    const refused = refusalCode(error)
    if (refused) {
      loginError.value = refused
      return
    }
    // NotAllowedError means the user cancelled the browser prompt.
    if (!(error instanceof Error && error.name === 'NotAllowedError')) passkeyError.value = true
    console.error(error)
  } finally {
    loggingIn.value = false
  }
}

function loginSuccesful() {
  //redirect to ReturnUrl otherwise to home using vue router
  if (!followReturnUrl()) {
    router.push({ name: RouteNames.AccountInfo })
  }
}

const webAuthnSupported = ref(false)

onMounted(() => {
  webAuthnSupported.value = browserSupportsWebAuthn()
})
</script>

<template>
  <div class="login-form" :class="position">
    <div class="login-background" id="LoginBackground"></div>
    <div class="login-wrapper" id="LoginWrapper">
      <Card class="login-card">
        <template #content>
          <div class="language-row"><LanguageSwitcher /></div>
          <div class="logo-wrapper"><BrandLogo class="logo" :src="logo" /></div>
          <h2>{{ t('title') }}</h2>
          <p v-if="branding.signInText" class="sign-in-text">{{ branding.signInText }}</p>
          <form class="inputs">
            <div class="input-label">
              <InputText
                id="UsernameInput"
                autofocus="true"
                autocomplete="email webauthn"
                :invalid="usernameError"
                v-model="username"
                :disabled="usernameDisabled"
                @keydown.enter="login"
                @focusout="triggerPassword"
              ></InputText>
              <label for="UsernameInput">{{ t('email') }}</label>
            </div>

            <div class="input-label" v-show="showPassword">
              <Password
                :inputProps="{ autocomplete: 'current-password' }"
                :invalid="passwordError"
                autocomplete="current-password"
                v-model="password"
                input-id="PasswordInput"
                :feedback="false"
                @keydown.enter="login"
                toggle-mask
              ></Password>
              <label for="PasswordInput">{{ t('password') }}</label>
              <RouterLink
                class="forgot-password"
                :to="{
                  name: RouteNames.ForgotPassword,
                  query: username ? { email: username } : {},
                }"
              >
                {{ t('forgot-password') }}
              </RouterLink>
            </div>

            <div class="input-label otp" v-if="showOtp">
              <InputOtp
                :length="6"
                :invalid="otpError"
                aria-autocomplete="one-time-code"
                v-model="otp"
                id="OtpInput"
              ></InputOtp>
              <label for="OtpInput">{{ t('otp') }}</label>
            </div>
          </form>

          <Message v-if="loginError" class="login-error" severity="error" :closable="false">
            {{ t(`error.${loginError}`) }}
          </Message>

          <div class="buttons">
            <Button severity="primary" @click="login" :disabled="loading">{{ t('submit') }}</Button>
            <Button
              v-if="webAuthnSupported && supportPasskeySignIn"
              severity="secondary"
              @click="loginWithPasskey"
              :disabled="loading"
            >
              <i class="fa-duotone fa-solid fa-key"></i>
              {{ t('passkey.submit') }}</Button
            >
            <small v-if="passkeyError" class="passkey-error">{{ t('passkey.error') }}</small>
          </div>

          <div class="third-party" v-if="externalProviders.length">
            <Divider />
            <div class="options">
              <Button severity="secondary">
                <i class="fa-brands fa-google"></i>
              </Button>
              <Button severity="secondary"><i class="fa-brands fa-microsoft"></i> </Button>
            </div>
          </div>
          <SupportLink />
        </template>
      </Card>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.login-form {
  display: grid;

  height: 100%;
  min-height: 0;
  width: 100%;
  min-width: 0;
  grid-template-columns: var(--desktop-layout-columns, auto);
  --wrapper-border: var(--border-width) solid var(--p-neutral-500);
  --layout-panel-width: var(--login-wrapper-width, 40rem);

  &.left {
    --desktop-layout-columns: var(--layout-panel-width) 1fr;

    .login-wrapper {
      border-right: var(--wrapper-border);
      grid-column: 1;
    }

    .login-background {
      grid-column: 2;
    }
  }

  &.center {
    --desktop-layout-columns: auto;
  }

  &.right {
    --desktop-layout-columns: 1fr var(--layout-panel-width);

    .login-wrapper {
      border-left: var(--wrapper-border);
      grid-column: 2;
    }

    .login-background {
      grid-column: 1;
    }
  }

  .login-wrapper {
    padding: 1rem;
    background-color: var(--login-wrapper-color);
    display: grid;
    grid-template-rows: var(--login-wrapper-top-spacing, 15dvh) auto 1fr;
    place-items: center;
    grid-row: 1;
    grid-column: 1;
  }

  .login-background {
    background-color: transparent;
    grid-row: 1;
    grid-column: 1;
  }

  @media (max-width: 1200px) {
    grid-template-columns: var(--mobile-layout-columns, auto);
    --login-wrapper-top-spacing: 10dvh;

    .login-wrapper {
      grid-column: 1;
    }

    .login-background {
      // display: none;
    }
  }
}

.login-card {
  width: 100%;
  grid-row: 2;
  max-width: 30rem;
  // margin: 0 auto;
  // margin-top: 10rem;

  .p-card-body {
    display: flex;
    flex-direction: column;
    align-items: center;

    .logo-wrapper {
      display: flex;

      .logo {
        max-width: 80%;
        margin: 0 auto;
      }
    }

    h2 {
      text-align: center;
    }

    .sign-in-text {
      margin: -0.5rem 0 1rem;
      text-align: center;
      white-space: pre-line;
      color: var(--p-text-muted-color);
    }

    .inputs,
    .buttons {
      width: 100%;
      display: flex;
      flex-direction: column;

      & > *:not(:last-child) {
        margin-bottom: 0.5rem;
      }
    }

    .language-row {
      width: 100%;
      display: flex;
      justify-content: flex-end;
    }

    .passkey-error {
      color: var(--p-red-500);
      text-align: center;
    }

    .third-party {
      .options {
        gap: 0.5rem;
        display: flex;
        justify-content: center;
      }
    }

    .input-label {
      display: grid;
      grid-template-rows: auto 1fr;

      label {
        grid-row: 1;
      }
    }

    .forgot-password {
      justify-self: end;
      margin-top: 0.25rem;
      font-size: 0.875rem;
      color: var(--p-primary-color);
    }

    .input-label.otp {
      .p-inputotp {
        justify-content: center;
      }
    }

    .inputs {
      margin-bottom: 1rem;

      .p-floatlabel {
        margin-top: 2rem;
      }

      .p-password {
        width: 100%;
      }
    }
  }
}
.login-error {
  margin-bottom: 1rem;
}
</style>
