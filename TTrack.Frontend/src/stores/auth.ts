import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { authApi } from '@/api/auth'
import { onSessionChange, refreshSession, setSession } from '@/api/client'
import type { Me, RegisterRequest } from '@/api/types'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<Me | null>(null)
  const ready = ref(false)
  let initializing: Promise<void> | null = null

  onSessionChange((auth) => {
    user.value = auth?.user ?? null
    if (auth) ready.value = true
  })

  const isAuthenticated = computed(() => user.value !== null)
  const isOwner = computed(() => user.value?.role === 'Owner')

  /**
   * On first load, try to resume the session from the refresh cookie. Safe to call many times. Without an answer from
   * the server it stays "not ready", so the next navigation tries again.
   */
  function init(): Promise<void> {
    if (ready.value) return Promise.resolve()
    initializing ??= refreshSession()
      .then(
        () => {
          ready.value = true
        },
        () => undefined,
      )
      .finally(() => {
        initializing = null
      })
    return initializing
  }

  async function login(email: string, password: string) {
    setSession(await authApi.login(email, password))
  }

  async function register(body: RegisterRequest) {
    setSession(await authApi.register(body))
  }

  async function logout() {
    try {
      await authApi.logout()
    } finally {
      setSession(null)
    }
  }

  /** After a profile change: keep the in-memory user in step without a new token. */
  function patchUser(patch: Partial<Me>) {
    if (user.value) user.value = { ...user.value, ...patch }
  }

  /**
   * Re-read who I am (role, names) from the server. The role on screen comes from the last sign-in/refresh, but an
   * owner can promote or demote me at any time; demotions surface as a 403 (handled in api/client.ts), promotions
   * don't, so check again whenever the tab comes back into view.
   */
  async function refreshMe() {
    if (!user.value) return
    try {
      patchUser(await authApi.me())
    } catch {
      // Not signed in any more is handled by the session listener; anything else can wait for the next try.
    }
  }

  if (typeof document !== 'undefined') {
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') void refreshMe()
    })
  }

  return { user, ready, isAuthenticated, isOwner, init, login, register, logout, patchUser, refreshMe }
})
