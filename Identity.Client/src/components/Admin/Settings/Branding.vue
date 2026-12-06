<script setup lang="ts">
import {
  AdminClient,
  BrandingImageDto,
  BrandingSettingsDto,
  SaveBrandingDto,
} from '@/resources/api-clients/identity-api-client'
import { currentLanguage } from '@/plugins/i18n'
import { useBrandingStore } from '@/stores/branding'
import { apiErrorMessage, useConfirmDialog } from '@/utils/dialogs'
import { useToast } from 'primevue'

/**
 * Settings > Branding (settings/branding): product name, colour, logo, favicon, sign-in text and
 * support address, with a live preview of the sign-in card. Saved changes are applied to this
 * app at once (stores/branding.ts) and show in the mails.
 */
const { t } = useTranslation('admin-settings')
const toast = useToast()
const { confirm } = useConfirmDialog()
const brandingStore = useBrandingStore()
const adminClient = new AdminClient()

const notify = (severity: 'success' | 'error', summary: string) =>
  toast.add({ severity, summary, life: 4000, group: 'notifications' })

const settings = ref<BrandingSettingsDto | null>(null)
const form = reactive({
  productName: '',
  primaryColor: '',
  supportUrl: '',
  signInTexts: {} as Record<string, string>,
})
const isLoading = ref(true)
const isSaving = ref(false)

const fill = (value: BrandingSettingsDto | null) => {
  settings.value = value
  if (!value) return
  form.productName = value.productName ?? ''
  form.primaryColor = value.primaryColor ?? ''
  form.supportUrl = value.supportUrl ?? ''
  form.signInTexts = Object.fromEntries(
    value.languages.map((language) => [language, value.signInTexts[language] ?? '']),
  )
}

/** After a save: the new branding applies to this app right away. */
const applied = async (value: BrandingSettingsDto | null) => {
  fill(value)
  await brandingStore.load()
}

onMounted(async () => {
  try {
    fill(await adminClient.admin_GetBrandingSettings())
  } catch (error) {
    console.error('Failed to load the branding:', error)
    notify('error', t('admin:toast.load-failed'))
  } finally {
    isLoading.value = false
  }
})

// Narrowing of `settings` doesn't reach into slots: plain values for the template.
const languages = computed(() => settings.value?.languages ?? [])
const logoUrl = computed(() => settings.value?.logoUrl ?? null)
const faviconUrl = computed(() => settings.value?.faviconUrl ?? null)
const maxImageBytes = computed(() => settings.value?.maxImageBytes ?? 256 * 1024)
const maxKb = computed(() => Math.round(maxImageBytes.value / 1024))
const imageUrl = (kind: 'logo' | 'favicon') => (kind === 'logo' ? logoUrl.value : faviconUrl.value)

const isOverridden = (key: string) => settings.value?.overridden.includes(key) ?? false
const languageLabel = (language: string) => t(`common:language.${language.toLowerCase()}`)

const isValidColor = computed(() => !form.primaryColor || /^#[0-9a-f]{6}$/i.test(form.primaryColor))
/** ColorPicker works with "rrggbb" (no #). */
const pickerColor = computed({
  get: () => (isValidColor.value && form.primaryColor ? form.primaryColor.slice(1) : '3b82f6'),
  set: (value: string) => (form.primaryColor = `#${value}`.toLowerCase()),
})

const save = async () => {
  isSaving.value = true
  try {
    await applied(
      await adminClient.admin_SaveBrandingSettings(
        new SaveBrandingDto({
          productName: form.productName.trim() || undefined,
          primaryColor: form.primaryColor.trim() || undefined,
          supportUrl: form.supportUrl.trim() || undefined,
          signInTexts: Object.fromEntries(
            Object.entries(form.signInTexts).filter(([, text]) => text.trim()),
          ),
        }),
      ),
    )
    notify('success', t('saved'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  } finally {
    isSaving.value = false
  }
}

const reset = async () => {
  const confirmed = await confirm({
    title: t('reset.title'),
    message: t('branding.reset.message'),
    confirm: { text: t('reset.button'), severity: 'danger' },
    cancel: { text: t('common:cancel'), severity: 'secondary' },
  })
  if (!confirmed) return
  try {
    await applied(await adminClient.admin_ResetBrandingSettings())
    notify('success', t('reset.done'))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  }
}

// Images: uploaded (and saved) as soon as a file is chosen.
type ImageKind = 'logo' | 'favicon'
const fileInputs = reactive<Record<ImageKind, HTMLInputElement | null>>({
  logo: null,
  favicon: null,
})
const uploading = ref<ImageKind | null>(null)
const accept: Record<ImageKind, string> = {
  logo: 'image/png,image/svg+xml,image/webp',
  favicon: 'image/x-icon,image/vnd.microsoft.icon,image/png,image/svg+xml,image/webp',
}

const readAsDataUrl = (file: File) =>
  new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve(String(reader.result))
    reader.onerror = () => reject(reader.error)
    reader.readAsDataURL(file)
  })

const upload = async (kind: ImageKind, event: Event) => {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (!file || !settings.value) return
  if (file.size > maxImageBytes.value) {
    notify('error', t('branding.image.too-large', { size: maxKb.value }))
    return
  }
  uploading.value = kind
  try {
    const data = await readAsDataUrl(file)
    await applied(await adminClient.admin_SaveBrandingImage(kind, new BrandingImageDto({ data })))
    notify('success', t(`branding.${kind}.saved`))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  } finally {
    uploading.value = null
  }
}

const removeImage = async (kind: ImageKind) => {
  uploading.value = kind
  try {
    await applied(await adminClient.admin_RemoveBrandingImage(kind))
    notify('success', t(`branding.${kind}.removed`))
  } catch (error) {
    notify('error', apiErrorMessage(error, t('save-failed')))
  } finally {
    uploading.value = null
  }
}

// Preview of the sign-in card with the values in the form (saved or not).
const previewLanguage = ref(currentLanguage.value)
const previewText = computed(() => form.signInTexts[previewLanguage.value]?.trim() || '')
const previewColor = computed(() =>
  isValidColor.value && form.primaryColor ? form.primaryColor : 'var(--p-primary-color)',
)
const previewName = computed(
  () => form.productName.trim() || settings.value?.effectiveProductName || '',
)
</script>

<template>
  <AdminPage
    :title="t('branding.title')"
    :description="t('branding.description')"
    icon="fa-duotone fa-palette"
    bare
  >
    <template #actions>
      <Button
        :label="t('reset.button')"
        icon="fa-duotone fa-rotate-left"
        severity="secondary"
        outlined
        :disabled="!settings || settings.overridden.length === 0"
        @click="reset"
      />
      <Button
        :label="t('common:save')"
        icon="fa-duotone fa-check"
        :loading="isSaving"
        :disabled="!settings || !isValidColor"
        @click="save"
      />
    </template>

    <div v-if="isLoading" class="settings-loading">
      <ProgressSpinner style="width: 2.5rem; height: 2.5rem" />
    </div>
    <div v-else-if="settings" class="branding-layout">
      <form class="settings-stack" @submit.prevent="save">
        <SettingsCard :title="t('branding.general.title')" icon="fa-duotone fa-signature">
          <SettingField
            :label="t('branding.product-name')"
            input-id="branding-name"
            :overridden="isOverridden('productName')"
            :default-value="settings.defaults.productName ?? null"
            :hint="t('branding.product-name.hint', { name: settings.effectiveProductName })"
          >
            <InputText id="branding-name" v-model="form.productName" maxlength="60" />
          </SettingField>
          <SettingField
            :label="t('branding.color')"
            input-id="branding-color"
            :overridden="isOverridden('primaryColor')"
            :default-value="settings.defaults.primaryColor ?? null"
            :hint="t('branding.color.hint')"
          >
            <div class="color-row">
              <ColorPicker v-model="pickerColor" format="hex" :aria-label="t('branding.color')" />
              <InputText
                id="branding-color"
                v-model="form.primaryColor"
                placeholder="#3b82f6"
                maxlength="7"
                :invalid="!isValidColor"
              />
              <Button
                v-if="form.primaryColor"
                icon="fa-duotone fa-xmark"
                severity="secondary"
                text
                rounded
                :aria-label="t('branding.color.clear')"
                v-tooltip.top="t('branding.color.clear')"
                @click="form.primaryColor = ''"
              />
            </div>
          </SettingField>
          <SettingField
            :label="t('branding.support-url')"
            input-id="branding-support"
            :overridden="isOverridden('supportUrl')"
            :default-value="settings.defaults.supportUrl ?? null"
            :hint="t('branding.support-url.hint')"
            class="span-all"
          >
            <InputText
              id="branding-support"
              v-model="form.supportUrl"
              placeholder="https://support.example.com"
            />
          </SettingField>
        </SettingsCard>

        <SettingsCard
          :title="t('branding.sign-in.title')"
          :description="t('branding.sign-in.description')"
          icon="fa-duotone fa-right-to-bracket"
        >
          <SettingField
            v-for="language in languages"
            :key="language"
            :label="languageLabel(language)"
            :input-id="`branding-text-${language}`"
            class="span-all"
          >
            <Textarea
              :id="`branding-text-${language}`"
              v-model="form.signInTexts[language]"
              rows="2"
              auto-resize
              maxlength="500"
              @focus="previewLanguage = language"
            />
          </SettingField>
        </SettingsCard>
        <button type="submit" hidden />
      </form>

      <div class="settings-stack">
        <SettingsCard
          :title="t('branding.images.title')"
          :description="t('branding.images.description', { size: maxKb })"
          icon="fa-duotone fa-image"
        >
          <div
            v-for="kind in ['logo', 'favicon'] as const"
            :key="kind"
            class="image-field span-all"
          >
            <div class="image-thumb" :class="kind">
              <img
                v-if="imageUrl(kind)"
                :src="imageUrl(kind) ?? undefined"
                :alt="t(`branding.${kind}`)"
              />
              <span v-else>{{ t('branding.image.built-in') }}</span>
            </div>
            <div class="image-text">
              <strong>{{ t(`branding.${kind}`) }}</strong>
              <small>{{ t(`branding.${kind}.hint`) }}</small>
              <div class="image-actions">
                <input
                  :ref="(el) => (fileInputs[kind] = el as HTMLInputElement | null)"
                  type="file"
                  :accept="accept[kind]"
                  hidden
                  @change="upload(kind, $event)"
                />
                <Button
                  :label="t('branding.image.upload')"
                  icon="fa-duotone fa-upload"
                  size="small"
                  outlined
                  :loading="uploading === kind"
                  @click="fileInputs[kind]?.click()"
                />
                <Button
                  v-if="imageUrl(kind)"
                  :label="t('common:remove')"
                  icon="fa-duotone fa-trash"
                  size="small"
                  severity="danger"
                  text
                  :disabled="uploading === kind"
                  @click="removeImage(kind)"
                />
              </div>
            </div>
          </div>
        </SettingsCard>

        <SettingsCard :title="t('branding.preview.title')" icon="fa-duotone fa-eye">
          <div class="span-all preview-controls">
            <SelectButton
              v-model="previewLanguage"
              :options="languages"
              :option-label="languageLabel"
              :allow-empty="false"
              :aria-label="t('common:language')"
            />
          </div>
          <div class="span-all preview-stage" :style="{ '--preview-color': previewColor }">
            <div class="preview-card">
              <BrandLogo class="preview-logo" :src="logoUrl" />
              <h3>{{ t('login:title') }}</h3>
              <p v-if="previewText" class="preview-text">{{ previewText }}</p>
              <div class="preview-input">{{ t('login:email') }}</div>
              <div class="preview-button">{{ t('login:submit') }}</div>
              <span v-if="form.supportUrl.trim()" class="preview-support">
                <i class="fa-duotone fa-life-ring" aria-hidden="true"></i>
                {{ t('common:support.link') }}
              </span>
              <small class="preview-name">{{ previewName }}</small>
            </div>
          </div>
        </SettingsCard>
      </div>
    </div>
  </AdminPage>
</template>

<style lang="scss" scoped>
@use './settings-shared.scss' as *;

.branding-layout {
  display: grid;
  grid-template-columns: minmax(0, 3fr) minmax(0, 2fr);
  gap: 1rem;
  align-items: start;
}

.color-row {
  display: flex;
  align-items: center;
  gap: 0.5rem;

  :deep(.p-inputtext) {
    flex: 1;
    min-width: 0;
  }
}

.image-field {
  display: flex;
  gap: 1rem;
  align-items: center;
}

.image-thumb {
  flex: 0 0 auto;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 7rem;
  height: 4.5rem;
  border: 1px dashed var(--p-content-border-color);
  border-radius: 6px;
  background: var(--p-content-hover-background);
  color: var(--p-text-muted-color);
  font-size: 0.75rem;
  text-align: center;
  padding: 0.35rem;

  &.favicon {
    width: 4.5rem;
  }

  img {
    max-width: 100%;
    max-height: 100%;
    object-fit: contain;
  }
}

.image-text {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
  min-width: 0;

  small {
    color: var(--p-text-muted-color);
  }
}

.image-actions {
  display: flex;
  gap: 0.25rem;
  flex-wrap: wrap;
  margin-top: 0.25rem;
}

.preview-controls {
  display: flex;
  justify-content: center;
}

.preview-stage {
  display: flex;
  justify-content: center;
  padding: 1.5rem 1rem;
  border-radius: 6px;
  background: linear-gradient(
    135deg,
    color-mix(in srgb, var(--preview-color) 25%, #0f172a),
    #0f172a
  );
}

.preview-card {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.75rem;
  width: 100%;
  max-width: 20rem;
  padding: 1.5rem;
  border-radius: 10px;
  background: var(--p-content-background);
  box-shadow: 0 10px 30px rgb(0 0 0 / 25%);

  .preview-logo {
    max-width: 70%;
    max-height: 4rem;
  }

  h3 {
    margin: 0;
  }

  .preview-text {
    margin: 0;
    text-align: center;
    white-space: pre-line;
    color: var(--p-text-muted-color);
    font-size: 0.88rem;
  }

  .preview-input {
    width: 100%;
    padding: 0.55rem 0.75rem;
    border: 1px solid var(--p-content-border-color);
    border-radius: 6px;
    color: var(--p-text-muted-color);
    font-size: 0.88rem;
  }

  .preview-button {
    width: 100%;
    padding: 0.55rem;
    border-radius: 6px;
    background: var(--preview-color);
    color: #fff;
    text-align: center;
    font-weight: 600;
  }

  .preview-support {
    color: var(--preview-color);
    font-size: 0.82rem;
  }

  .preview-name {
    color: var(--p-text-muted-color);
  }
}

@media (max-width: 1100px) {
  .branding-layout {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
