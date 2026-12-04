<script setup lang="ts">
import ConfirmDialog from '@/components/Common/Dialogs/ConfirmDialog.vue'
import {
  UsersClient,
  TwoFactorStatusDto,
  TwoFactorCodeDto,
} from '@/resources/api-clients/identity-api-client'
import { useDialog } from 'primevue'

const dialog = useDialog()
const { t } = useTranslation('security')

interface Emits {
  (e: 'enable2fa'): void
  (e: 'disable2fa'): void
  (e: 'generate-codes', code: string): void
}

const codeInput = () => ({
  label: t('two-factor.code.label'),
  placeholder: '123456',
  autocomplete: 'one-time-code',
})

const emit = defineEmits<Emits>()

const usersClient = new UsersClient()

const twoFactorStatus = ref<TwoFactorStatusDto | null>(null)
const isFetchingTwoFactor = ref(false)
const isDisabling2fa = ref(false)

onMounted(async () => {
  await loadTwoFactorStatus()
})

const loadTwoFactorStatus = async () => {
  isFetchingTwoFactor.value = true
  try {
    twoFactorStatus.value = await usersClient.get2faStatus()
  } catch (error) {
    console.error('Failed to load 2FA status:', error)
  } finally {
    isFetchingTwoFactor.value = false
  }
}

const handleEnable2fa = () => {
  emit('enable2fa')
}

const handleGenerateRecoveryCodes = () => {
  dialog.open(ConfirmDialog, {
    data: {
      title: t('two-factor.regenerate-dialog.title'),
      message: t('two-factor.regenerate-dialog.message'),
      confirm: {
        text: t('two-factor.regenerate-dialog.confirm'),
        severity: 'warn',
      },
      cancel: {
        text: t('common:cancel'),
        severity: 'secondary',
      },
      input: codeInput(),
    },
    props: {
      style: {
        maxWidth: '40rem',
        width: '100%',
        // width: "50vw",
      },
      modal: true,
      closable: false,
      dismissableMask: false,
      closeOnEscape: false,
      showHeader: false,
    },
    onClose: (opt) => {
      if (typeof opt?.data === 'string') {
        emit('generate-codes', opt.data)
      }
    },
  })
}

const handleDisable2fa = async () => {
  isDisabling2fa.value = true
  dialog.open(ConfirmDialog, {
    data: {
      title: t('two-factor.disable-dialog.title'),
      message: t('two-factor.disable-dialog.message'),
      confirm: {
        text: t('two-factor.disable-dialog.confirm'),
        severity: 'danger',
      },
      cancel: {
        text: t('common:cancel'),
        severity: 'secondary',
      },
      input: codeInput(),
    },
    props: {
      style: {
        maxWidth: '40rem',
        width: '100%',
        // width: "50vw",
      },
      modal: true,
      closable: false,
      dismissableMask: false,
      closeOnEscape: false,
      showHeader: false,
    },
    onClose: async (opt) => {
      try {
        if (typeof opt?.data !== 'string') return
        await usersClient.disable2fa(new TwoFactorCodeDto({ code: opt.data }))
        await loadTwoFactorStatus()
        emit('disable2fa')
      } catch (error) {
        console.error('Failed to disable 2FA:', error)
      } finally {
        isDisabling2fa.value = false
      }
    },
  })
}

const refresh2faStatus = async () => {
  await loadTwoFactorStatus()
}

defineExpose({
  refresh2faStatus,
})
</script>

<template>
  <div class="security-section">
    <div class="subsection-header">
      <div class="subsection-title">
        <i class="fa-duotone fa-shield-halved"></i>
        <h3>{{ t('two-factor.title') }}</h3>
      </div>
    </div>

    <div class="section-details">
      <p class="section-description">{{ t('two-factor.description') }}</p>

      <div v-if="isFetchingTwoFactor" class="loading-state">
        <ProgressSpinner />
        <p>{{ t('two-factor.loading') }}</p>
      </div>

      <div v-else-if="!twoFactorStatus?.is2faEnabled" class="two-factor-status">
        <div class="status-info">
          <i class="fa-duotone fa-circle-exclamation status-icon warning"></i>
          <div class="status-text">
            <h4>{{ t('two-factor.disabled.title') }}</h4>
            <p>{{ t('two-factor.disabled.text') }}</p>
          </div>
        </div>
        <Button
          :label="t('two-factor.enable')"
          icon="fa-duotone fa-plus"
          severity="secondary"
          outlined
          :loading="isFetchingTwoFactor"
          @click="handleEnable2fa"
        />
      </div>

      <div v-else class="two-factor-status enabled">
        <div class="status-info">
          <i class="fa-duotone fa-circle-check status-icon success"></i>
          <div class="status-text">
            <h4>{{ t('two-factor.enabled.title') }}</h4>
            <p>{{ t('two-factor.enabled.text') }}</p>
          </div>
        </div>
        <div class="two-factor-actions">
          <Button
            :label="t('two-factor.regenerate')"
            icon="fa-duotone fa-arrows-rotate"
            severity="info"
            text
            @click="handleGenerateRecoveryCodes"
          />
          <Button
            :label="t('two-factor.disable')"
            icon="fa-duotone fa-xmark"
            severity="danger"
            text
            :loading="isDisabling2fa"
            @click="handleDisable2fa"
          />
        </div>
      </div>
    </div>
  </div>
</template>

<style lang="scss" scoped>
@use '../account-shared.scss' as *;

.two-factor-status {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 1.5rem;
  gap: 1rem;

  &.enabled {
    background-color: rgba(34, 197, 94, 0.05);
  }

  .status-text {
    h4 {
      margin: 0 0 0.25rem 0;
      font-size: 1.1rem;
    }

    p {
      margin: 0;
      color: var(--p-surface-600);
      font-size: 0.9rem;
    }
  }

  .two-factor-actions {
    display: flex;
    gap: 0.5rem;
  }
}

@media (max-width: 768px) {
  .two-factor-status {
    flex-direction: column;
    align-items: stretch;

    button {
      width: 100%;
    }
  }
}
</style>
