import './assets/main.css'
import './assets/font-awesome/index.scss'

import { createApp } from 'vue'

import Pinia from './utils/pinia'
import PrimeVueUtil from './utils/primevue'
import I18n, { initI18n } from './plugins/i18n'

import App from './App.vue'
import router from './router'
import { useBrandingStore } from './stores/branding'

const app = createApp(App)

app.use(Pinia)
app.use(PrimeVueUtil)
app.use(I18n)
app.use(router)

// The texts of the starting language and the branding (colour, logo, title) are loaded before
// the first render, so the page doesn't flash the built-in look.
void Promise.all([
  initI18n().catch((error) => console.error('Failed to load the translations:', error)),
  useBrandingStore().load(),
]).finally(() => app.mount('#app'))
