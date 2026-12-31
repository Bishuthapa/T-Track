import { defineStore } from 'pinia'
import { ref } from 'vue'
import type { Me } from '@web/api/types'
import { onSessionChange, refreshSession } from '@/api/client'
import { errorText } from '@/api/errors'

export const useSession = defineStore('session', () => {
  const user = ref<Me | null>(null)
  const state = ref<'starting' | 'offline' | 'ready'>('starting')

  /** Why the last start() ended "offline": not always the connection. */
  const error = ref('')

  onSessionChange((next) => {
    user.value = next
  })

  /** Resume from the stored token. No answer from home = "offline", with a Retry; never a sign-out. */
  async function start() {
    state.value = 'starting'
    try {
      await refreshSession()
      state.value = 'ready'
    } catch (e) {
      error.value = errorText(e)
      state.value = 'offline'
    }
  }

  return { user, state, error, start }
})
