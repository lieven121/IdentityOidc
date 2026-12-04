<script setup lang="ts">
import RecoveryCard from '@/components/AccountRecovery/RecoveryCard.vue'
import {
  AccountErrorDto,
  IdentityClient,
  SetPasswordWithCodeDto,
} from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'

// Also the invite page (/accept-invite): the user chooses their first password.
const props = defineProps<{ mode: 'reset' | 'invite' }>()

const { t } = useTranslation('account-recovery')
const route = useRoute()
const identityClient = new IdentityClient()

const query = (value: unknown) => (Array.isArray(value) ? value[0] : value)?.toString() ?? ''
const userId = computed(() => query(route.query.userId))
const code = computed(() => query(route.query.code))
const hasLink = computed(() => !!userId.value && !!code.value)

const password = ref('')
const confirmPassword = ref('')
const isSaving = ref(false)
const done = ref(false)
const error = ref<'invalid-link' | 'password-too-weak' | 'failed' | null>(null)

const prefix = computed(() => (props.mode === 'invite' ? 'invite' : 'reset'))
const mismatch = computed(() => !!confirmPassword.value && password.value !== confirmPassword.value)
const requirements = computed(() => [
  { text: t('password.requirement.length'), valid: password.value.length >= 8 },
  { text: t('password.requirement.uppercase'), valid: /[A-Z]/.test(password.value) },
  { text: t('password.requirement.lowercase'), valid: /[a-z]/.test(password.value) },
  { text: t('password.requirement.number'), valid: /[0-9]/.test(password.value) },
])
const canSubmit = computed(
  () =>
    !!password.value &&
    password.value === confirmPassword.value &&
    requirements.value.every((r) => r.valid),
)

const submit = async () => {
  if (!canSubmit.value) return
  isSaving.value = true
  error.value = null
  try {
    const dto = new SetPasswordWithCodeDto({
      userId: userId.value,
      code: code.value,
      newPassword: password.value,
    })
    if (props.mode === 'invite') await identityClient.acceptInvite(dto)
    else await identityClient.resetPasswordWithCode(dto)
    done.value = true
  } catch (e) {
    // The generated client throws the parsed body for a 400.
    const codes = e instanceof AccountErrorDto ? (e.errors ?? []) : []
    if (codes.includes('invalid-link')) error.value = 'invalid-link'
    else if (codes.includes('password-too-weak')) error.value = 'password-too-weak'
    else {
      error.value = 'failed'
      console.error('Failed to set the password:', e)
    }
  } finally {
    isSaving.value = false
  }
}
</script>

<template>
  <RecoveryCard
    :title="t(`${prefix}.title`)"
    :icon="mode === 'invite' ? 'fa-duotone fa-envelope-open-text' : 'fa-duotone fa-key'"
  >
    <Message v-if="done" severity="success" :closable="false">{{ t(`${prefix}.done`) }}</Message>

    <template v-else-if="!hasLink || error === 'invalid-link'">
      <Message severity="error" :closable="false">{{ t(`${prefix}.invalid-link`) }}</Message>
      <div v-if="mode === 'reset'" class="recovery-buttons">
        <RouterLink :to="{ name: RouteNames.ForgotPassword }" custom v-slot="{ navigate }">
          <Button :label="t('reset.request-new')" @click="navigate" />
        </RouterLink>
      </div>
    </template>

    <template v-else>
      <p class="recovery-text">{{ t(`${prefix}.description`) }}</p>
      <Message v-if="error" severity="error" :closable="false">
        {{ error === 'password-too-weak' ? t('password.too-weak') : t('common:error.generic') }}
      </Message>
      <form class="recovery-form" @submit.prevent="submit">
        <div class="field">
          <label for="new-password">{{ t('password.new') }}</label>
          <Password
            v-model="password"
            input-id="new-password"
            :input-props="{ autocomplete: 'new-password' }"
            :feedback="false"
            toggle-mask
          />
          <ul class="requirements">
            <li
              v-for="requirement in requirements"
              :key="requirement.text"
              :class="{ valid: requirement.valid }"
            >
              <i
                :class="requirement.valid ? 'fa-duotone fa-check' : 'fa-duotone fa-xmark'"
                aria-hidden="true"
              ></i>
              {{ requirement.text }}
            </li>
          </ul>
        </div>
        <div class="field">
          <label for="confirm-password">{{ t('password.confirm') }}</label>
          <Password
            v-model="confirmPassword"
            input-id="confirm-password"
            :input-props="{ autocomplete: 'new-password' }"
            :feedback="false"
            :invalid="mismatch"
            toggle-mask
          />
          <small v-if="mismatch" class="mismatch">{{ t('password.mismatch') }}</small>
        </div>
        <Button
          type="submit"
          :label="t(`${prefix}.submit`)"
          :loading="isSaving"
          :disabled="!canSubmit"
        />
      </form>
    </template>

    <div class="recovery-buttons">
      <RouterLink :to="{ name: RouteNames.Login }" custom v-slot="{ navigate }">
        <Button
          :label="done ? t('sign-in') : t('back-to-login')"
          :severity="done ? 'primary' : 'secondary'"
          :text="!done"
          @click="navigate"
        />
      </RouterLink>
    </div>
  </RecoveryCard>
</template>

<style lang="scss" scoped>
.requirements {
  list-style: none;
  margin: 0.25rem 0 0;
  padding: 0;
  font-size: 0.85rem;
  color: var(--p-text-muted-color);

  li.valid {
    color: var(--p-green-600);
  }

  i {
    width: 1.25rem;
  }
}

.mismatch {
  color: var(--p-red-500);
}
</style>
