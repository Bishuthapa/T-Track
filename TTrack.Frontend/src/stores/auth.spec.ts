import { AxiosError } from 'axios'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { api, setSession } from '@/api/client'
import { useAuthStore } from './auth'

describe('auth store', () => {
  const original = api.defaults.adapter
  beforeEach(() => {
    setSession(null)
    setActivePinia(createPinia())
  })
  afterEach(() => {
    api.defaults.adapter = original
    setSession(null)
  })

  it('opens without an answer from the server, and resumes the session once it is back', async () => {
    let up = false
    api.defaults.adapter = async (config) => {
      if (!up) throw new AxiosError('Network Error', 'ERR_NETWORK', config)
      const user = { userId: 'u1', email: 'me@example.com', displayName: 'Me', householdId: 1, householdName: 'Home', role: 'Owner' }
      return { data: { accessToken: 'a', expiresAt: '', user }, status: 200, statusText: '', headers: {}, config }
    }
    const auth = useAuthStore()

    await auth.init() // must not throw: the router waits for it before showing anything
    expect(auth.isAuthenticated).toBe(false)

    up = true
    await auth.init()
    expect(auth.isAuthenticated).toBe(true)
  })
})
