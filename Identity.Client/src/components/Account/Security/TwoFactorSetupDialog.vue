<script setup lang="ts">
import {
  TwoFactorSetupDto,
  UsersClient,
  Enable2faDto,
  RecoveryCodesDto,
} from '@/resources/api-clients/identity-api-client'
import encodeQR from 'qr'

interface Props {
  visible: boolean
  twoFactorSetup: TwoFactorSetupDto | null
  isLoading?: boolean
}

interface Emits {
  (e: 'update:visible', value: boolean): void
  (e: 'confirm', data: RecoveryCodesDto): void
}

const props = withDefaults(defineProps<Props>(), {
  isLoading: false,
})

const qrCode = computed(() => {
  if (props.twoFactorSetup?.authenticatorUri) {
    const svg = encodeQR(props.twoFactorSetup?.authenticatorUri, 'svg')
    return `data:image/svg+xml;base64,${btoa(svg)}`
  }
  return null
})

const emit = defineEmits<Emits>()

const usersClient = new UsersClient()
const { t } = useTranslation('security')

const recoveryCode = ref('')
const isEnabling = ref(false)

const handleConfirm = async () => {
  if (!recoveryCode.value || recoveryCode.value.length !== 6) {
    return
  }

  isEnabling.value = true
  try {
    const enable2faDto = new Enable2faDto({
      code: recoveryCode.value,
    })
    const recoveryCodesData = await usersClient.enable2fa(enable2faDto)
    if (recoveryCodesData) {
      emit('confirm', recoveryCodesData)
      recoveryCode.value = ''
      emit('update:visible', false)
    }
  } catch (error) {
    console.error('Failed to enable 2FA:', error)
  } finally {
    isEnabling.value = false
  }
}

const handleCancel = () => {
  recoveryCode.value = ''
  emit('update:visible', false)
}
</script>

<template>
  <Dialog
    :visible="visible"
    :header="t('two-factor.setup.title')"
    :modal="true"
    class="two-factor-setup-dialog"
    @update:visible="(val) => emit('update:visible', val)"
  >
    <div class="setup-content">
      <p class="section-description">{{ t('two-factor.setup.scan') }}</p>
      <div v-if="twoFactorSetup" class="setup-form">
        <div class="qr-code-section">
          <img v-if="qrCode" :src="qrCode" :alt="t('two-factor.setup.qr-alt')" class="qr-code" />
        </div>
        <p class="or-text">{{ t('two-factor.setup.or') }}</p>
        <CopyField
          :label="t('two-factor.setup.manual-key')"
          :value="twoFactorSetup.sharedKey"
          readonly
        />
        <CopyField
          :label="t('two-factor.setup.manual-uri')"
          value="otpauth://totp..."
          :extended-value="props.twoFactorSetup?.authenticatorUri"
          readonly
        />
        <div class="verification-field">
          <LabelInput :label="t('two-factor.setup.verification-code')" input-id="verification-code">
            <template #default="{ inputId }">
              <InputOtp
                v-model="recoveryCode"
                :length="6"
                input-type="text"
                :id="inputId"
                :placeholder="t('two-factor.setup.verification-placeholder')"
              />
            </template>
          </LabelInput>
        </div>
      </div>
    </div>
    <template #footer>
      <Button :label="t('common:cancel')" icon="fa-duotone fa-xmark" @click="handleCancel" text />
      <Button
        :label="t('common:confirm')"
        icon="fa-duotone fa-check"
        @click="handleConfirm"
        :loading="isEnabling"
        :disabled="!recoveryCode || recoveryCode.length !== 6"
      />
    </template>
  </Dialog>
</template>

<style lang="scss" scoped>
.two-factor-setup-dialog {
  :deep(.p-dialog-content) {
    padding: 1.5rem;
  }
}

.setup-content {
  display: flex;
  flex-direction: column;
  gap: 1.5rem;

  .setup-form {
    display: flex;
    flex-direction: column;
    gap: 1rem;

    .qr-code-section {
      display: flex;
      justify-content: center;
      padding: 1rem;
      background: var(--surface-section);
      border-radius: var(--border-radius);

      .qr-code {
        max-width: 200px;
        height: auto;
      }
    }

    .or-text {
      text-align: center;
      color: var(--text-color-secondary);
      margin: 0;
      font-size: 0.9rem;
    }

    .manual-entry {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;

      label {
        font-weight: 600;
        font-size: 0.9rem;
      }

      .key-input {
        font-family: monospace;
        font-size: 0.85rem;
      }
    }

    .verification-field {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;

      label {
        font-weight: 600;
        font-size: 0.9rem;
      }
    }
  }
}

.section-description {
  margin: 0;
  color: var(--text-color-secondary);
  font-size: 0.9rem;
}
</style>
