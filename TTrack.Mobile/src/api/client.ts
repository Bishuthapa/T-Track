import axios, { isAxiosError, type AxiosError } from 'axios'
import { SecureStorage } from '@aparajita/capacitor-secure-storage'
import type { AuthResponse, Me } from '@web/api/types'

/** `AuthResponse` plus the refresh token: what /auth/mobile/* answers. */
interface MobileAuth extends AuthResponse {
  refreshToken: string
}

declare module 'axios' {
  interface AxiosRequestConfig {
    skipAuthRefresh?: boolean
    _retried?: boolean
  }
}

const SERVER = 'ttrack.server'
const REFRESH = 'ttrack.refresh'

export const api = axios.create({ timeout: 15_000 })

let accessToken: string | null = null
let onUser: (user: Me | null) => void = () => undefined

/** Called with the person on sign-in / refresh, and with null when the session is over. */
export function onSessionChange(listener: (user: Me | null) => void): void {
  onUser = listener
}

export const serverUrl = () => localStorage.getItem(SERVER) ?? ''

/** The home API's address, without a trailing slash. Blank = same origin (browser dev only). */
export function setServerUrl(url: string): void {
  localStorage.setItem(SERVER, url.trim().replace(/\/+$/, ''))
}

/** Goes up with every sign-out, so an answer asked for before one can't sign the person back in. */
let signOuts = 0

async function keep(auth: MobileAuth): Promise<void> {
  // Store first: the server has already retired the old token.
  await SecureStorage.set(REFRESH, auth.refreshToken)
  accessToken = auth.accessToken
  onUser(auth.user)
}

async function forget(): Promise<void> {
  accessToken = null
  try {
    await SecureStorage.remove(REFRESH)
  } finally {
    onUser(null)
  }
}

export async function login(email: string, password: string): Promise<void> {
  const r = await api.post<MobileAuth>('/auth/mobile/login', { email, password }, { skipAuthRefresh: true })
  await keep(r.data)
}

/** Always signs this phone out, reachable or not: the token is deleted from it. */
export async function logout(): Promise<void> {
  signOuts++
  try {
    const refreshToken = await SecureStorage.get(REFRESH)
    await api.post('/auth/mobile/logout', { refreshToken }, { skipAuthRefresh: true })
  } catch {
    // unreachable, or the token can't be read: it expires on the server by itself
  }
  await forget()
}

let inFlight: Promise<boolean> | null = null

/**
 * One refresh at a time, however many requests failed: the server rotates the token, and a second use of the old one
 * looks like theft. False = signed out. Throws when there was no usable answer, so the person stays signed in.
 */
export function refreshSession(): Promise<boolean> {
  inFlight ??= (async () => {
    const before = signOuts
    const refreshToken = await SecureStorage.get(REFRESH)
    if (!refreshToken) return false
    try {
      const r = await api.post<MobileAuth>('/auth/mobile/refresh', { refreshToken }, { skipAuthRefresh: true })
      if (before !== signOuts) {
        // Signed out while waiting: end the session this answer just renewed, and keep nothing of it.
        void api.post('/auth/mobile/logout', { refreshToken: r.data.refreshToken }, { skipAuthRefresh: true }).catch(() => undefined)
        return false
      }
      await keep(r.data)
      return true
    } catch (e) {
      if (before !== signOuts) return false
      const status = isAxiosError(e) ? e.response?.status : undefined
      if (status !== 401 && status !== 403) throw e
      await forget()
      return false
    }
  })().finally(() => {
    inFlight = null
  })
  return inFlight
}

api.interceptors.request.use((config) => {
  config.baseURL = `${serverUrl()}/api/v1`
  if (accessToken) config.headers.set('Authorization', `Bearer ${accessToken}`)
  return config
})

api.interceptors.response.use(undefined, async (error: AxiosError) => {
  const config = error.config
  const status = error.response?.status
  if ((status !== 401 && status !== 403) || !config || config.skipAuthRefresh || config._retried) throw error
  if (!(await refreshSession())) throw error
  config._retried = true
  config.headers.set('Authorization', `Bearer ${accessToken}`)
  return api.request(config)
})
