import { defineStore } from 'pinia'
import { ref, watch } from 'vue'
import { meApi } from '@/api/household'
import type { UserSettings } from '@/api/types'

const DEFAULTS: UserSettings = { calendarDisplay: 'Both', theme: 'System', defaultReportScope: 'Household' }
const darkQuery = typeof window !== 'undefined' && window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null

/** The signed-in person's own preferences (theme, calendar display). Theme is applied to <html> as .app-dark. */
export const usePreferencesStore = defineStore('preferences', () => {
  const settings = ref<UserSettings>({ ...DEFAULTS })
  const loaded = ref(false)
  /** What is on screen right now — reactive, so it follows the OS when the theme is "System". */
  const isDark = ref(false)

  function applyTheme() {
    isDark.value = settings.value.theme === 'Dark' || (settings.value.theme === 'System' && !!darkQuery?.matches)
    document.documentElement.classList.toggle('app-dark', isDark.value)
  }

  darkQuery?.addEventListener('change', applyTheme)
  watch(() => settings.value.theme, applyTheme, { immediate: true })

  async function load() {
    settings.value = await meApi.settings()
    loaded.value = true
  }

  async function save(next: UserSettings) {
    settings.value = await meApi.updateSettings(next)
  }

  function reset() {
    settings.value = { ...DEFAULTS }
    loaded.value = false
  }

  return { settings, loaded, isDark, load, save, reset }
})
