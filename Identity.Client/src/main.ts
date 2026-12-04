import './assets/main.css'
import './assets/font-awesome/index.scss'

import { createApp } from 'vue'

import Pinia from './utils/pinia'
import PrimeVueUtil from './utils/primevue'
import I18n, { initI18n } from './plugins/i18n'

import App from './App.vue'
import router from './router'

const app = createApp(App)

app.use(Pinia)
app.use(PrimeVueUtil)
app.use(I18n)
app.use(router)

// The texts of the starting language are loaded before the first render.
initI18n()
  .catch((error) => console.error('Failed to load the translations:', error))
  .finally(() => app.mount('#app'))
