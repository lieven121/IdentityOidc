<script setup lang="ts">
import { AuditCategory } from '@/resources/api-clients/identity-api-client'
import AuditLogTable from './AuditLogTable.vue'
import LogSettingsDialog from './LogSettingsDialog.vue'

const { t } = useTranslation('admin-logs')
const showSettings = ref(false)
</script>

<template>
  <AdminPage
    :title="t('audit.title')"
    :description="t('audit.description')"
    icon="fa-duotone fa-clipboard-list"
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
    <AuditLogTable
      :categories="[
        AuditCategory.Admin,
        AuditCategory.Account,
        AuditCategory.Mail,
        AuditCategory.Deactivation,
      ]"
      variant="audit"
    />
    <LogSettingsDialog v-model:visible="showSettings" />
  </AdminPage>
</template>
