import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AxiosError, type InternalAxiosRequestConfig } from 'axios'

const vault = new Map<string, string>()
vi.mock('@aparajita/capacitor-secure-storage', () => ({
  SecureStorage: {
    get: async (k: string) => vault.get(k) ?? null,
    set: async (k: string, v: string) => void vault.set(k, v),
    remove: async (k: string) => vault.delete(k),
  },
}))

const { api, refreshSession } = await import('./client')

const calls: string[] = []
let refreshStatus = 200

function answer(config: InternalAxiosRequestConfig, status: number, data: unknown = {}) {
  const response = { config, status, data, statusText: '', headers: {} }
  if (status < 300) return Promise.resolve(response)
  return Promise.reject(new AxiosError('no', undefined, config, {}, response))
}

api.defaults.adapter = (config) => {
  calls.push(config.url!)
  if (config.url === '/auth/mobile/refresh')
    return answer(config, refreshStatus, { accessToken: 'new', refreshToken: 'r2', user: { userId: 'u' } })
  return answer(config, config.headers.get('Authorization') === 'Bearer new' ? 200 : 401)
}

beforeEach(() => {
  vault.clear()
  vault.set('ttrack.refresh', 'r1')
  calls.length = 0
  refreshStatus = 200
})

describe('mobile session', () => {
  it('keeps the session when the server gives no usable answer', async () => {
    refreshStatus = 500
    await expect(refreshSession()).rejects.toThrow()
    expect(vault.get('ttrack.refresh')).toBe('r1')
  })

  it('forgets the token only when the server refuses it', async () => {
    refreshStatus = 401
    expect(await refreshSession()).toBe(false)
    expect(vault.has('ttrack.refresh')).toBe(false)
  })

  it('refreshes once for many failed requests, stores the new token and retries', async () => {
    await Promise.all([api.get('/accounts'), api.get('/categories')])
    expect(calls.filter((c) => c === '/auth/mobile/refresh')).toHaveLength(1)
    expect(vault.get('ttrack.refresh')).toBe('r2')
  })
})
