<script setup lang="ts">
import CopyField from '@/components/Common/CopyField.vue'
import type { ApplicationSecretDto } from '@/resources/api-clients/identity-api-client'

const { t } = useTranslation('admin-apps')

const visible = defineModel<boolean>('visible', { required: true })

defineProps<{
  secret: ApplicationSecretDto | null
}>()
</script>

<template>
  <Dialog
    v-model:visible="visible"
    :header="t('secret-dialog.title')"
    :modal="true"
    :closable="false"
    :style="{ width: '40rem' }"
    :breakpoints="{ '640px': '90vw' }"
  >
    <div v-if="secret" class="secret-content">
      <Message severity="warn" :closable="false">
        {{ t('secret-dialog.warning') }}
      </Message>
      <CopyField :label="t('field.client-id')" :value="secret.clientId" />
      <CopyField :label="t('field.client-secret')" :value="secret.clientSecret ?? ''" />
    </div>
    <template #footer>
      <Button :label="t('secret-dialog.stored')" severity="primary" @click="visible = false" />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
.secret-content {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
</style>
