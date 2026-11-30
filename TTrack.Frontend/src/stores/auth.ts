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
  })

  const isAuthenticated = computed(() => user.value !== null)
  const isOwner = computed(() => user.value?.role === 'Owner')

  /** On first load, try to resume the session from the refresh cookie. Safe to call many times. */
  function init(): Promise<void> {
    if (ready.value) return Promise.resolve()
    initializing ??= refreshSession().then(() => {
      ready.value = true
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

  return { user, ready, isAuthenticated, isOwner, init, login, register, logout, patchUser }
})
