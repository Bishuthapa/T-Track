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
let userId: string | null = null
let switched = false
const listeners = new Set<(auth: AuthResponse | null) => void>()

/** Called with the new session after sign-in / refresh, and with null when the session is gone. */
export function onSessionChange(listener: (auth: AuthResponse | null) => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function setSession(auth: AuthResponse | null): void {
  accessToken = auth?.accessToken ?? null
  userId = auth?.user.userId ?? null
  switched = false
  listeners.forEach((l) => l(auth))
}

let identityChanged: () => void = () => undefined

/**
 * What to do when a refresh comes back as a DIFFERENT person: the refresh cookie is shared by all tabs, so someone
 * else signed in from another one. The app reloads (router/index.ts), which clears every screen and store at once.
 */
export function onIdentityChange(handler: () => void): void {
  identityChanged = handler
}

const SIGN_OUT_PENDING = 'ttrack.signOutPending'
let signOutPending = false

/**
 * A sign-out the server hasn't confirmed. Only the server can end the session (its cookie is out of our reach), so this
 * is remembered on the device: until it is confirmed, the cookie must never be used to sign the person in again.
 */
export function isSignOutPending(): boolean {
  try {
    return signOutPending || localStorage.getItem(SIGN_OUT_PENDING) !== null
  } catch {
    return signOutPending // storage blocked: remembered until the page closes
  }
}

export function setSignOutPending(pending: boolean): void {
  signOutPending = pending
  try {
    if (pending) localStorage.setItem(SIGN_OUT_PENDING, '1')
    else localStorage.removeItem(SIGN_OUT_PENDING)
  } catch {
    // storage blocked: see above
  }
}

/** Ends the session on the server. Throws when it can't be reached; the sign-out then stays pending. */
export async function endSession(): Promise<void> {
  setSignOutPending(true) // first: the page may be closed before the answer comes
  await api.post('/auth/logout', null, { skipAuthRefresh: true, timeout: 10_000 })
  setSignOutPending(false)
}

let inFlight: Promise<AuthResponse | null> | null = null
const RETRY_AFTER_ROTATION_MS = 300

/**
 * Exchange the refresh cookie for a new access token. However many requests fail with 401 at once, only ONE
 * refresh call is made (the server rotates the token, so a second parallel refresh would look like token theft
 * and sign the user out everywhere). Null = signed out; it throws when the server gave no usable answer.
 */
export function refreshSession(): Promise<AuthResponse | null> {
  if (switched) return Promise.resolve(null) // the page is about to reload
  const attempt = () => api.post<AuthResponse>('/auth/refresh', null, { skipAuthRefresh: true })
  inFlight ??= (isSignOutPending() ? endSession().then(() => null) : attempt())
    // 409 = another tab refreshed with the same cookie a moment ago; the browser now holds the new cookie. Retry once.
    .catch(async (e: unknown) => {
      if (!isAxiosError(e) || e.response?.status !== 409) throw e
      await new Promise((r) => setTimeout(r, RETRY_AFTER_ROTATION_MS))
      return attempt()
    })
    .then((r) => {
      if (!r || isSignOutPending()) {
        setSession(null) // signed out, possibly while this refresh was under way
        return null
      }
      if (userId && r.data.user.userId !== userId) {
        // Don't take over the session here: the screens still show the first person's data, and the request that
        // triggered this must fail rather than be repeated in the second person's name.
        switched = true
        identityChanged()
        return null
      }
      setSession(r.data)
      return r.data
    })
    .catch((e: unknown) => {
      // Only the server saying "no" ends the session. When the home PC restarts or the connection drops there is no
      // answer: the person stays signed in, keeps what they typed, and can try again.
      const status = isAxiosError(e) ? e.response?.status : undefined
      if (status !== 401 && status !== 403) throw e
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

  const session = await refreshSession().catch((e: unknown) => {
    throw status === 401 ? e : error // "can't reach T-Track" explains more than a bare 401; a 403 already says why
  })
  if (!session) throw error
  config._retried = true
  config.headers.set('Authorization', `Bearer ${session.accessToken}`)
  return api.request(config)
})
