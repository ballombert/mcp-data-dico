import { createApp } from 'vue'
import { createVuetify } from 'vuetify'
import App from './App.vue'
import { router } from './router'
import '@mdi/font/css/materialdesignicons.css'
import 'vuetify/styles'
import './style.css'

const vuetify = createVuetify({
  theme: {
    defaultTheme: 'dataDico',
    themes: {
      dataDico: {
        dark: false,
        colors: {
          primary: '#226b66',
          secondary: '#526579',
          surface: '#ffffff',
          background: '#f5f7fa',
          error: '#a63c3c',
          success: '#24744a',
          warning: '#805311',
        },
      },
    },
  },
})

createApp(App).use(router).use(vuetify).mount('#app')
