import { AxiosError } from 'axios'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { api, isSignOutPending, refreshSession, setSession, setSignOutPending } from '@/api/client'
import { useAuthStore } from './auth'

describe('auth store', () => {
  const original = api.defaults.adapter
  beforeEach(() => {
    setSession(null)
    setSignOutPending(false)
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

  describe('signing out while T-Track is unreachable', () => {
    const user = { userId: 'u1', email: 'me@example.com', displayName: 'Me', householdId: 1, householdName: 'Home', role: 'Owner' }
    let up: boolean
    let calls: string[]
    beforeEach(() => {
      up = true
      calls = []
      api.defaults.adapter = async (config) => {
        calls.push(config.url!)
        if (!up) throw new AxiosError('Network Error', 'ERR_NETWORK', config)
        return { data: { accessToken: 'a', expiresAt: '', user }, status: 200, statusText: '', headers: {}, config }
      }
    })
    async function signOutOffline() {
      const auth = useAuthStore()
      await auth.init()
      up = false
      await auth.logout()
      return auth
    }

    it('stays signed out, and ends the session once the server is back', async () => {
      const auth = await signOutOffline()
      expect([auth.isAuthenticated, auth.signOutUnconfirmed]).toEqual([false, true])

      setActivePinia(createPinia()) // the page is opened again, still offline, then online
      const reopened = useAuthStore()
      calls = []
      await reopened.init()
      expect([reopened.isAuthenticated, reopened.signOutUnconfirmed]).toEqual([false, true])
      up = true
      await reopened.init()
      expect([reopened.isAuthenticated, reopened.signOutUnconfirmed]).toEqual([false, false])
      expect(calls).toEqual(['/auth/logout', '/auth/logout']) // never /auth/refresh: that would sign them in again
    })

    it('another open tab does not sign the person in again either', async () => {
      await signOutOffline()
      up = true
      calls = []
      expect(await refreshSession()).toBeNull()
      expect(calls).toEqual(['/auth/logout'])
    })

    it('a new sign-in replaces the waiting sign-out', async () => {
      const auth = await signOutOffline()
      up = true
      await auth.login('me@example.com', 'x')
      expect([auth.isAuthenticated, isSignOutPending()]).toEqual([true, false])
    })

    it('a normal sign-out leaves nothing waiting', async () => {
      const auth = useAuthStore()
      await auth.init()
      await auth.logout()
      expect([auth.isAuthenticated, auth.signOutUnconfirmed, isSignOutPending()]).toEqual([false, false, false])
    })
  })
})
