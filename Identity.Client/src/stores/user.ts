import { UpdateUserDto, UserDto, UsersClient } from '@/resources/api-clients/identity-api-client'
import { currentLanguage, setLanguage } from '@/plugins/i18n'
import { RouteNames } from '@/router/routes'
import { defineStore } from 'pinia'

export const useUserStore = defineStore('user', () => {
  const usersClient = new UsersClient()
  const user: Ref<UserDto | null> = ref(null)
  const roles = ref<string[] | null>(null)

  const router = useRouter()

  const isLoading = computed(() => {
    if (user.value === null) return true
    if (roles.value === null) return true
    if (isUpdating.value) return true
    return false
  })

  async function loadUser() {
    user.value = await usersClient.currentUser()
    // The language saved in the profile wins over this browser's choice.
    const language = user.value?.language
    if (language && language !== currentLanguage.value) await setLanguage(language)
    if (states.isAuthenticated.value) {
      roles.value = (await usersClient.getCurrentUserRoles()) ?? []
    }
  }

  const isAdmin = computed(() => {
    if (roles.value === null) return false
    return roles.value?.includes('Admin') ?? false
  })

  async function logout() {
    await router.push({ name: RouteNames.Logout })
  }

  const isUpdating = ref(false)
  async function updateUser(updatedUser: UserDto) {
    if (isUpdating.value) return
    isUpdating.value = true
    try {
      user.value = await usersClient.updateUser(updatedUser)
    } finally {
      isUpdating.value = false
    }
  }

  /** Switches the UI language and, when signed in, saves it to the profile (used for mails). */
  async function changeLanguage(language: string) {
    await setLanguage(language)
    if (!states.isAuthenticated.value || user.value?.language === currentLanguage.value) return
    try {
      user.value = await usersClient.updateUser(
        new UpdateUserDto({ language: currentLanguage.value }),
      )
    } catch (error) {
      // The UI language is switched anyway; only the profile keeps the old one.
      console.error('Failed to save the language:', error)
    }
  }

  const states = {
    isAuthenticated: computed(() => user.value?.email != null),
    user: readonly(user),
    roles: readonly(roles),
    isAdmin,
    isLoading,
  }

  const functions = { loadUser, logout, updateUser, changeLanguage }

  return { ...states, ...functions }
})
