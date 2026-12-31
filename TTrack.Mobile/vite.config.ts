/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// `@web` = small pure helpers and API types shared with the web app, so money and dates are written once.
// Dev in a browser: leave the server address blank and /api is proxied to the local API.
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
      '@web': fileURLToPath(new URL('../TTrack.Frontend/src', import.meta.url)),
    },
  },
  server: {
    port: 5174,
    strictPort: true,
    fs: { allow: ['..'] },
    proxy: { '/api': { target: process.env.TTRACK_API ?? 'http://localhost:5180', changeOrigin: true } },
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
  },
})
