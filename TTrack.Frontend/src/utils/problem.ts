import { isAxiosError } from 'axios'
import type { Problem } from '@/api/types'

export interface ParsedError {
  /** One message for a toast or banner. */
  message: string
  /** First error per camelCase field, to show under each input. */
  fields: Record<string, string>
  status?: number
}

/** Turns any thrown error (usually an axios error carrying ProblemDetails) into something a form can show. */
export function parseError(error: unknown): ParsedError {
  if (isAxiosError<Problem>(error)) {
    const status = error.response?.status
    const problem = error.response?.data
    if (!error.response) return { message: 'Cannot reach T-Track. Check your connection (and Tailscale).', fields: {} }
    if (status === 429) return { message: 'Too many attempts. Wait a minute and try again.', fields: {}, status }

    const fields: Record<string, string> = {}
    for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
      if (messages?.length) fields[key] = messages[0]!
    }
    const message =
      Object.keys(fields).length > 0
        ? 'Please fix the highlighted fields.'
        : (problem?.detail ?? problem?.title ?? `Request failed (${status}).`)
    return { message, fields, status }
  }
  return { message: error instanceof Error ? error.message : 'Something went wrong.', fields: {} }
}
