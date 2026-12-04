<script setup lang="ts">
import { UserDto } from '@/resources/api-clients/identity-api-client'

const userStore = useUserStore()
const { t } = useTranslation('account')

const user = ref<UserDto>()
watch(
  () => userStore.user,
  (newUser) => {
    if (newUser) {
      user.value = new UserDto({ ...newUser, roles: [...(newUser.roles ?? [])] })
    }
  },
  { immediate: true },
)

const handleUpdate = async () => {
  if (user.value) {
    await userStore.updateUser(user.value)
  }
}
</script>

<template>
  <Card v-if="user" class="account-card account-info-card">
    <template #title>
      <div class="card-header">
        <div class="title-section">
          <i class="fa-duotone fa-user"></i>
          <h1>{{ t('title') }}</h1>
        </div>
      </div>
    </template>
    <template #content>
      <div class="info-section">
        <p class="section-description">{{ t('description') }}</p>

        <div class="fields">
          <div class="field">
            <label for="email">{{ t('email.label') }}</label>
            <InputText id="email" :value="user.email" readonly disabled />
            <small class="field-hint">{{ t('email.hint') }}</small>
          </div>

          <div class="field">
            <label for="roles">{{ t('roles.label') }}</label>

            <div class="flex">
              <Tag v-for="role in userStore.roles" :key="role" :value="role" />
            </div>
          </div>

          <div class="field">
            <label for="username">{{ t('username.label') }}</label>
            <InputText id="username" v-model="user.username" />
            <small class="field-hint">{{ t('username.hint') }}</small>
          </div>

          <div class="field">
            <label>{{ t('common:language') }}</label>
            <LanguageSwitcher />
            <small class="field-hint">{{ t('language.hint') }}</small>
          </div>

          <!-- Joined date field removed as it's not available in UserDto -->
        </div>

        <div class="actions align-right">
          <Button
            :label="t('save')"
            icon="fa-duotone fa-check"
            severity="success"
            :loading="userStore.isLoading"
            @click="handleUpdate"
          />
        </div>
      </div>
    </template>
  </Card>

  <Card v-else class="account-info-card">
    <template #content>
      <div class="loading-state">
        <ProgressSpinner />
        <p>{{ t('loading') }}</p>
      </div>
    </template>
  </Card>
</template>

<style lang="scss" scoped>
@use './account-shared.scss' as *;

.info-section {
  gap: 2rem;
}
</style>
