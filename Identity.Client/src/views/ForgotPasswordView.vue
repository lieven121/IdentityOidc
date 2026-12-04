<script setup lang="ts">
import RecoveryCard from '@/components/AccountRecovery/RecoveryCard.vue'
import { ForgotPasswordDto, IdentityClient } from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'

const { t } = useTranslation('account-recovery')
const route = useRoute()
const identityClient = new IdentityClient()

const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const isSending = ref(false)
const sent = ref(false)
const failed = ref(false)

const submit = async () => {
  if (!email.value.trim()) return
  isSending.value = true
  failed.value = false
  try {
    await identityClient.forgotPassword(new ForgotPasswordDto({ email: email.value.trim() }))
    sent.value = true
  } catch (error) {
    console.error('Failed to request a password reset:', error)
    failed.value = true
  } finally {
    isSending.value = false
  }
}
</script>

<template>
  <RecoveryCard :title="t('forgot.title')" icon="fa-duotone fa-key">
    <Message v-if="sent" severity="success" :closable="false">{{ t('forgot.sent') }}</Message>
    <template v-else>
      <p class="recovery-text">{{ t('forgot.description') }}</p>
      <Message v-if="failed" severity="error" :closable="false">
        {{ t('common:error.generic') }}
      </Message>
      <form class="recovery-form" @submit.prevent="submit">
        <div class="field">
          <label for="forgot-email">{{ t('field.email') }}</label>
          <InputText
            id="forgot-email"
            v-model="email"
            type="email"
            autocomplete="email"
            autofocus
            required
          />
        </div>
        <Button
          type="submit"
          :label="t('forgot.submit')"
          :loading="isSending"
          :disabled="!email.trim()"
        />
      </form>
    </template>
    <div class="recovery-buttons">
      <RouterLink :to="{ name: RouteNames.Login }" custom v-slot="{ navigate }">
        <Button :label="t('back-to-login')" severity="secondary" text @click="navigate" />
      </RouterLink>
    </div>
  </RecoveryCard>
</template>
