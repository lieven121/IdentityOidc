<script setup lang="ts">
import { AuditCategory } from '@/resources/api-clients/identity-api-client'
import AuditLogTable from './AuditLogTable.vue'
import LogSettingsDialog from './LogSettingsDialog.vue'

const { t } = useTranslation('admin-logs')
const showSettings = ref(false)
</script>

<template>
  <AdminPage
    :title="t('sign-in.title')"
    :description="t('sign-in.description')"
    icon="fa-duotone fa-right-to-bracket"
  >
    <template #actions>
      <Button
        :label="t('settings.button')"
        icon="fa-duotone fa-clock-rotate-left"
        severity="secondary"
        outlined
        @click="showSettings = true"
      />
    </template>
    <AuditLogTable :categories="[AuditCategory.SignIn, AuditCategory.Token]" variant="sign-in" />
    <LogSettingsDialog v-model:visible="showSettings" />
  </AdminPage>
</template>
