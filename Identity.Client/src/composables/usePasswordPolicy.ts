import { IdentityClient, PasswordPolicyDto } from '@/resources/api-clients/identity-api-client'
import type { MaybeRefOrGetter } from 'vue'

/** Until the server answers: the appsettings defaults. */
const fallback = new PasswordPolicyDto({
  requiredLength: 8,
  requireDigit: true,
  requireLowercase: true,
  requireUppercase: true,
  requireNonAlphanumeric: false,
  requiredUniqueChars: 1,
})

const policy = ref<PasswordPolicyDto>(fallback)
let loading: Promise<void> | null = null

function load() {
  // Once per page load; the admin can change the rules, a reload picks that up.
  loading ??= new IdentityClient()
    .passwordPolicy()
    .then((value) => {
      if (value) policy.value = value
    })
    .catch((error) => {
      loading = null
      console.error('Failed to load the password policy:', error)
    })
  return loading
}

/**
 * The password rules in force (security policies, GET /api/password-policy) as a checklist for
 * a password field, checked like ASP.NET Identity's PasswordValidator. Texts: common namespace.
 */
export function usePasswordPolicy(password: MaybeRefOrGetter<string>) {
  const { t } = useTranslation('common')
  void load()

  const requirements = computed(() => {
    const value = toValue(password) ?? ''
    const rules = policy.value
    const list = [
      {
        key: 'length',
        text: t('password.requirement.length', { count: rules.requiredLength ?? 1 }),
        valid: value.length >= (rules.requiredLength ?? 1),
      },
    ]
    if (rules.requireUppercase)
      list.push({
        key: 'uppercase',
        text: t('password.requirement.uppercase'),
        valid: /\p{Lu}/u.test(value),
      })
    if (rules.requireLowercase)
      list.push({
        key: 'lowercase',
        text: t('password.requirement.lowercase'),
        valid: /\p{Ll}/u.test(value),
      })
    if (rules.requireDigit)
      list.push({
        key: 'number',
        text: t('password.requirement.number'),
        valid: /\p{Nd}/u.test(value),
      })
    if (rules.requireNonAlphanumeric)
      list.push({
        key: 'special',
        text: t('password.requirement.special'),
        valid: /[^\p{L}\p{Nd}]/u.test(value),
      })
    if ((rules.requiredUniqueChars ?? 1) > 1)
      list.push({
        key: 'unique',
        text: t('password.requirement.unique', { count: rules.requiredUniqueChars }),
        valid: new Set(value).size >= (rules.requiredUniqueChars ?? 1),
      })
    return list
  })

  const isValid = computed(() => requirements.value.every((r) => r.valid))

  return { policy: readonly(policy), requirements, isValid }
}
