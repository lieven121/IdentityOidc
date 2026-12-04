---
name: i18n
description: Add or change user-facing texts (client or server) in the Identity app. Use whenever a Vue component, a mail or an API message shows text to a user.
---

# Translations

Every text a user sees comes from the translation files in `Translations/` (repo root). Never hard-code
a user-facing string in a `.vue` file, a store or an endpoint.

## Layout

```
Translations/
  nl-BE/{namespace}.json          client: bundled by vite/translations.ts (virtual:translations)
  fr-BE/{namespace}.json
  en-US/{namespace}.json
  server/
    nl-BE/{namespace}.json        backend only: embedded in Identity.App (ServerTranslations)
    fr-BE/{namespace}.json
    en-US/{namespace}.json
```

- The languages are the folders: adding `Translations/de-BE/` (and `Translations/server/de-BE/`) adds a
  language. There is no list to keep in sync.
- The default language is `nl-BE` (`defaultTranslationLanguage` in `vite/translations-core.ts` and
  `ServerTranslations.DefaultLanguage`; keep them equal).
- A namespace is one file per language. Client and server namespaces never share a name (the
  server mail texts are `mail`, so no client file is called `mail.json`).
- One namespace per feature or page (`login`, `security`, `admin-users`, ...); shared words (buttons
  such as cancel, save, close) go in `common.json`.

## Rules

- Each file is a flat JSON object `{ "key": "text" }`, no nesting.
- Keys are lowercase and dot-separated: `password.error.too-short`. A hyphen is allowed only inside a
  segment.
- Values are non-empty text.
- Every namespace exists in every language and has the same keys: write nl-BE, fr-BE and en-US
  together (Belgian Dutch and Belgian French).
- Files are sorted by key with 2-space indentation; `npm run i18n` does this for you.

## Commands (in `Identity.Client`)

- `npm run i18n`: sorts and formats every file, then validates.
- `npm run i18n:check`: fails when a file is not formatted or breaks a rule (run before committing).

`vp dev` and `vp build` also validate the client files: a broken rule is a build error, shown as the
error overlay in dev. Editing a file in dev updates the texts in the browser without a reload.

## Client usage

`useTranslation` (i18next-vue) is auto-imported. Pass the namespace of the component; reach other
namespaces with a `ns:` prefix:

```vue
<script setup lang="ts">
const { t } = useTranslation('security')
const message = computed(() => t('passkeys.remove-dialog.message', { name: passkey.name }))
</script>

<template>
  <h3>{{ t('password.title') }}</h3>
  <Button :label="t('common:cancel')" />
</template>
```

- Interpolation uses `{{name}}` in the JSON.
- Texts computed in `<script>` must be re-evaluated when the language changes: call `t` inside a
  `computed`, a template or an event handler, not once at setup.
- The language: `src/plugins/i18n.ts` (`setLanguage`, `currentLanguage`); `LanguageSwitcher.vue`
  switches it and saves it to the user's profile when signed in. API requests send it as
  `Accept-Language`.

## Server usage

Inject `ServerTranslations` (singleton):

```csharp
var culture = translations.ResolveCulture(user, httpContext); // user.Language -> Accept-Language -> nl-BE
var text = translations.Get("mail", "invite.subject", culture, appName);
```

For API error messages (the `messages` namespace) inject the scoped `ApiMessages`, which uses the
request's `Accept-Language` (the SPA sends its UI language):

```csharp
return TypedResults.Conflict(messages.Get("role.exists", name));
```

- Arguments use .NET composite format (`{0}`) in the server JSON.
- A missing key falls back to the default language, then to `"{ns}:{key}"`.
- Add new server files under `Translations/server/{language}/`; they are embedded automatically.
