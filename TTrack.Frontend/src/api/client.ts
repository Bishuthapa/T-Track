import axios, { type AxiosError, type InternalAxiosRequestConfig } from 'axios'
import type { AuthResponse } from './types'

declare module 'axios' {
  interface AxiosRequestConfig {
    /** Don't try a token refresh on 401 (auth endpoints themselves). */
    skipAuthRefresh?: boolean
    /** Set after one refresh-and-retry, so a request is retried at most once. */
    _retried?: boolean
  }
}

/**
 * The one HTTP client. Access token lives only in memory; the refresh token is an HTTP-only cookie the browser
 * sends to /api/v1/auth/* by itself (AUTH-AND-SETTINGS D2).
 */
export const api = axios.create({ baseURL: '/api/v1', withCredentials: true })

let accessToken: string | null = null
const listeners = new Set<(auth: AuthResponse | null) => void>()

/** Called with the new session after sign-in / refresh, and with null when the session is gone. */
export function onSessionChange(listener: (auth: AuthResponse | null) => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function setSession(auth: AuthResponse | null): void {
  accessToken = auth?.accessToken ?? null
  listeners.forEach((l) => l(auth))
}

let inFlight: Promise<AuthResponse | null> | null = null

/**
 * Exchange the refresh cookie for a new access token. However many requests fail with 401 at once, only ONE
 * refresh call is made (the server rotates the token, so a second parallel refresh would look like token theft
 * and sign the user out everywhere).
 */
export function refreshSession(): Promise<AuthResponse | null> {
  inFlight ??= api
    .post<AuthResponse>('/auth/refresh', null, { skipAuthRefresh: true })
    .then((r) => {
      setSession(r.data)
      return r.data
    })
    .catch(() => {
      setSession(null)
      return null
    })
    .finally(() => {
      inFlight = null
    })
  return inFlight
}

api.interceptors.request.use((config: InternalAxiosRequestConfig) => {
  if (accessToken) config.headers.set('Authorization', `Bearer ${accessToken}`)
  return config
})

api.interceptors.response.use(undefined, async (error: AxiosError) => {
  const config = error.config
  if (error.response?.status !== 401 || !config || config.skipAuthRefresh || config._retried) throw error

  const session = await refreshSession()
  if (!session) throw error
  config._retried = true
  config.headers.set('Authorization', `Bearer ${session.accessToken}`)
  return api.request(config)
})
