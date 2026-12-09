import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'
import vuetify from 'vite-plugin-vuetify'

export default defineConfig({
  plugins: [vue(), vuetify({ autoImport: true })],
  build: { outDir: '../DataDico/wwwroot', emptyOutDir: true },
  server: { proxy: { '/api': 'http://127.0.0.1:5178' } },
  test: {
    environment: 'jsdom',
    server: { deps: { inline: ['vuetify'] } },
  },
})
