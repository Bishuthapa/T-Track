import { isAxiosError } from 'axios'
import type { Problem } from '@web/api/types'

/** One line a person can act on, from a ProblemDetails answer or from no answer at all. */
export function errorText(error: unknown): string {
  if (!isAxiosError<Problem>(error)) return 'Something went wrong.'
  // 502-504: Tailscale answered, but T-Track behind it didn't.
  if (!error.response || [502, 503, 504].includes(error.response.status)) return 'Cannot reach T-Track. Check Tailscale and that the home PC is on.'
  if (error.response.status === 429) return 'Too many attempts. Wait a minute and try again.'
  const problem = error.response.data
  return Object.values(problem?.errors ?? {})[0]?.[0] ?? problem?.detail ?? problem?.title ?? `Request failed (${error.response.status}).`
}

/**
 * Sign-in only: an address that answers but has no app sign-in (an older T-Track, or a wrong port). T-Track gives a
 * reason (`detail`) with its own refusals; a 401 without one means the address has no such route.
 */
export function signInErrorText(error: unknown): string {
  if (isAxiosError<Problem>(error) && error.response) {
    const { status, data } = error.response
    if (status === 404 || status === 405 || (status === 401 && !data?.detail)) {
      return 'No app sign-in at this address. Check the port, or update T-Track on the home PC.'
    }
  }
  return errorText(error)
}
