import type { Options } from 'unplugin-auto-import/types'

export const autoImportOptions: Options = {
  include: [/\.[tj]sx?$/, /\.vue$/, /\.vue\?vue/],

  imports: [
    'vue',
    'vue-router',
    'pinia',
    '@vueuse/core',
    {
      'i18next-vue': ['useTranslation'],
    },
  ],

  // Keep empty: `ignore` shifts the indices unimport dedupes on and silently drops imports.
  ignore: [],

  dirs: [
    './src/composables/**',
    './src/stores/**',
    // The generated client only: the extension file is copied into it by NSwag.
    './src/resources/api-clients/identity-api-client.ts',
  ],

  dts: './auto-imports.d.ts',
  vueTemplate: false,
  viteOptimizeDeps: true,
  injectAtEnd: true,
}
