/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// Dev: the browser only ever talks to http://localhost:5173. /api is proxied to the API, so the refresh-token
// cookie is same-origin and no CORS is needed. Production: the API serves this build from wwwroot (same origin).
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': { target: process.env.TTRACK_API ?? 'http://localhost:5180', changeOrigin: true },
      '/health': { target: process.env.TTRACK_API ?? 'http://localhost:5180', changeOrigin: true },
    },
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
  },
})
