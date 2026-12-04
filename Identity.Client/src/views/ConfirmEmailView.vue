<script setup lang="ts">
import RecoveryCard from '@/components/AccountRecovery/RecoveryCard.vue'
import { ConfirmEmailDto, IdentityClient } from '@/resources/api-clients/identity-api-client'
import { RouteNames } from '@/router/routes'

const { t } = useTranslation('account-recovery')
const route = useRoute()
const identityClient = new IdentityClient()

const query = (value: unknown) => (Array.isArray(value) ? value[0] : value)?.toString() ?? ''
const state = ref<'loading' | 'done' | 'invalid'>('loading')

onMounted(async () => {
  const userId = query(route.query.userId)
  const code = query(route.query.code)
  if (!userId || !code) {
    state.value = 'invalid'
    return
  }
  try {
    await identityClient.confirmEmail(new ConfirmEmailDto({ userId, code }))
    state.value = 'done'
  } catch (error) {
    console.error('Failed to confirm the email address:', error)
    state.value = 'invalid'
  }
})
</script>

<template>
  <RecoveryCard :title="t('confirm.title')" icon="fa-duotone fa-envelope-circle-check">
    <ProgressSpinner v-if="state === 'loading'" />
    <Message v-else-if="state === 'done'" severity="success" :closable="false">
      {{ t('confirm.done') }}
    </Message>
    <Message v-else severity="error" :closable="false">{{ t('confirm.invalid-link') }}</Message>
    <div class="recovery-buttons">
      <RouterLink :to="{ name: RouteNames.Login }" custom v-slot="{ navigate }">
        <Button :label="t('sign-in')" @click="navigate" />
      </RouterLink>
    </div>
  </RecoveryCard>
</template>
