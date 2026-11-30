import axios, { isAxiosError, type AxiosError, type InternalAxiosRequestConfig } from 'axios'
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
const RETRY_AFTER_ROTATION_MS = 300

/**
 * Exchange the refresh cookie for a new access token. However many requests fail with 401 at once, only ONE
 * refresh call is made (the server rotates the token, so a second parallel refresh would look like token theft
 * and sign the user out everywhere).
 */
export function refreshSession(): Promise<AuthResponse | null> {
  const attempt = () => api.post<AuthResponse>('/auth/refresh', null, { skipAuthRefresh: true })
  inFlight ??= attempt()
    // 409 = another tab refreshed with the same cookie a moment ago; the browser now holds the new cookie. Retry once.
    .catch(async (e: unknown) => {
      if (!isAxiosError(e) || e.response?.status !== 409) throw e
      await new Promise((r) => setTimeout(r, RETRY_AFTER_ROTATION_MS))
      return attempt()
    })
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
  // 401: the access token expired. 403: the person's role may have changed since the token was issued (the server
  // reads it from the database) — a refresh brings the screen's role up to date, then the request is tried once more.
  const status = error.response?.status
  if ((status !== 401 && status !== 403) || !config || config.skipAuthRefresh || config._retried) throw error

  const session = await refreshSession()
  if (!session) throw error
  config._retried = true
  config.headers.set('Authorization', `Bearer ${session.accessToken}`)
  return api.request(config)
})
