import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  plugins: [vue()],
  build: { outDir: '../DataDico/wwwroot', emptyOutDir: true },
  server: { proxy: { '/api': 'http://127.0.0.1:5178' } },
  test: { environment: 'jsdom' },
})
