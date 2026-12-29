import { AxiosError, AxiosHeaders, type AxiosAdapter, type InternalAxiosRequestConfig } from 'axios'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, onIdentityChange, onSessionChange, refreshSession, setSession } from './client'
import type { AuthResponse } from './types'

const session = (token: string): AuthResponse => ({
  accessToken: token,
  expiresAt: new Date(Date.now() + 900_000).toISOString(),
  user: { userId: 'u1', email: 'me@example.com', displayName: 'Me', householdId: 1, householdName: 'Home', role: 'Owner' },
})

function reply(config: InternalAxiosRequestConfig, status: number, data: unknown = {}) {
  const response = { data, status, statusText: String(status), headers: {}, config }
  if (status >= 400) return Promise.reject(new AxiosError('fail', String(status), config, null, response))
  return Promise.resolve(response)
}

/**
 * A fake server: /auth/refresh returns `refreshResult`; other calls succeed only with the newest token.
 * With a stale token it answers 401 — or 403 for /owner-only, as the real API does when a role changed.
 */
function fakeServer(refreshResult: () => number) {
  let refreshCalls = 0
  const seenAuth: string[] = []
  const adapter: AxiosAdapter = async (config) => {
    if (config.url === '/auth/refresh') {
      refreshCalls++
      await new Promise((r) => setTimeout(r, 10))
      const status = refreshResult()
      return reply(config, status, status === 200 ? session('fresh') : {})
    }
    const auth = AxiosHeaders.from(config.headers).get('Authorization') as string | undefined
    seenAuth.push(auth ?? '')
    if (auth === 'Bearer fresh') return reply(config, 200, { ok: config.url })
    return reply(config, config.url === '/owner-only' ? 403 : 401)
  }
  return { adapter, refreshCalls: () => refreshCalls, seenAuth }
}

describe('api client', () => {
  let original: typeof api.defaults.adapter
  beforeEach(() => {
    original = api.defaults.adapter
    setSession(session('stale'))
  })
  afterEach(() => {
    api.defaults.adapter = original
    setSession(null)
  })

  it('sends the access token', async () => {
    const server = fakeServer(() => 200)
    api.defaults.adapter = server.adapter
    setSession(session('fresh'))
    await api.get('/me')
    expect(server.seenAuth).toEqual(['Bearer fresh'])
  })

  it('refreshes ONCE for many parallel 401s, then retries each request once', async () => {
    const server = fakeServer(() => 200)
    api.defaults.adapter = server.adapter

    const results = await Promise.all([api.get('/a'), api.get('/b'), api.get('/c')])

    expect(server.refreshCalls()).toBe(1)
    expect(results.map((r) => r.data.ok)).toEqual(['/a', '/b', '/c'])
  })

  it('gives up and clears the session when refresh fails', async () => {
    const server = fakeServer(() => 401)
    api.defaults.adapter = server.adapter
    const listener = vi.fn()
    const stop = onSessionChange(listener)

    await expect(api.get('/a')).rejects.toMatchObject({ response: { status: 401 } })

    expect(server.refreshCalls()).toBe(1)
    expect(listener).toHaveBeenLastCalledWith(null)
    stop()
  })

  it('does not try to refresh for auth endpoints', async () => {
    const server = fakeServer(() => 200)
    api.defaults.adapter = server.adapter
    await expect(api.post('/auth/login', {}, { skipAuthRefresh: true })).rejects.toBeTruthy()
    expect(server.refreshCalls()).toBe(0)
  })

  it('on 403 refreshes once (picking up a changed role) and retries (review finding)', async () => {
    const server = fakeServer(() => 200)
    api.defaults.adapter = server.adapter
    const listener = vi.fn()
    const stop = onSessionChange(listener)

    const result = await api.get('/owner-only')

    expect(result.data.ok).toBe('/owner-only')
    expect(server.refreshCalls()).toBe(1)
    expect(listener).toHaveBeenCalledWith(expect.objectContaining({ accessToken: 'fresh' }))
    stop()
  })

  it('a 409 from refresh (another tab just rotated the cookie) is retried once, not treated as signed out', async () => {
    const answers = [409, 200]
    const server = fakeServer(() => answers.shift() ?? 200)
    api.defaults.adapter = server.adapter

    const auth = await refreshSession()

    expect(auth?.accessToken).toBe('fresh')
    expect(server.refreshCalls()).toBe(2)
  })

  it("never repeats one person's request as another who signed in from a second tab (PR #9 review)", async () => {
    const sent: string[] = []
    api.defaults.adapter = async (config) => {
      if (config.url === '/auth/refresh') return reply(config, 200, { ...session('rams'), user: { ...session('x').user, userId: 'u2' } })
      sent.push(String(AxiosHeaders.from(config.headers).get('Authorization')))
      return reply(config, 401)
    }
    const switched = vi.fn()
    const listener = vi.fn()
    onIdentityChange(switched)
    const stop = onSessionChange(listener)

    await expect(api.post('/transactions', { amount: 50 })).rejects.toBeTruthy()

    expect(sent).toEqual(['Bearer stale']) // only the first try, as the first person
    expect(switched).toHaveBeenCalledOnce() // the app reloads and starts clean
    expect(listener).not.toHaveBeenCalled() // no screen may mix the two people
    stop()
  })

  it.each([
    ['the PC is unreachable', undefined],
    ['the server fails', 500],
    ['too many attempts', 429],
  ])('keeps the person signed in when a refresh gets no answer: %s', async (_, status) => {
    api.defaults.adapter = async (config) => {
      if (config.url !== '/auth/refresh') return reply(config, 401)
      if (status) return reply(config, status)
      throw new AxiosError('Network Error', 'ERR_NETWORK', config)
    }
    const listener = vi.fn()
    const stop = onSessionChange(listener)

    // The caller learns the real reason, not "401".
    await expect(api.post('/transactions', {})).rejects.toSatisfy((e: AxiosError) => e.response?.status === status)

    expect(listener).not.toHaveBeenCalled()
    api.defaults.adapter = fakeServer(() => 200).adapter
    expect((await api.get('/a')).data.ok).toBe('/a') // and it works again once the server is back
    stop()
  })

  it('refreshSession() shares one in-flight call', async () => {
    const server = fakeServer(() => 200)
    api.defaults.adapter = server.adapter
    const [a, b] = await Promise.all([refreshSession(), refreshSession()])
    expect(server.refreshCalls()).toBe(1)
    expect(a).toBe(b)
  })
})
