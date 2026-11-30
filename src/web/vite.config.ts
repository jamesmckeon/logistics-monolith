import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import react from '@vitejs/plugin-react'
import { type Plugin, loadEnv } from 'vite'
import { defineConfig } from 'vitest/config'

const apiUrlPlaceholder = '%VITE_API_URL%'

/**
 * Writes staticwebapp.config.json into the build with this environment's API in the CSP's connect-src, so
 * each environment's web app may call only its own API.
 */
function staticWebAppConfig(apiUrl: string | undefined): Plugin {
  return {
    name: 'static-web-app-config',
    apply: 'build',
    generateBundle() {
      if (apiUrl === undefined || apiUrl.trim() === '') {
        throw new Error("Setting VITE_API_URL is missing. Set it in this environment's .env file.")
      }

      const template = readFileSync(resolve(import.meta.dirname, 'staticwebapp.config.json'), 'utf8')

      this.emitFile({
        type: 'asset',
        fileName: 'staticwebapp.config.json',
        source: template.replaceAll(apiUrlPlaceholder, apiUrl),
      })
    },
  }
}

// https://vite.dev/config/
export default defineConfig(({ mode }) => ({
  plugins: [react(), staticWebAppConfig(loadEnv(mode, import.meta.dirname)['VITE_API_URL'])],
  build: {
    rolldownOptions: {
      input: {
        main: resolve(import.meta.dirname, 'index.html'),
        // Entra sends sign-in and sign-out responses to this page, which hands them to the app.
        redirect: resolve(import.meta.dirname, 'redirect.html'),
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/testing/setup.ts'],
    // Every mock starts each test afresh, so answers one test set up but didn't use never reach the next
    mockReset: true,
  },
}))
