import { AxiosError, type InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it } from 'vitest'
import { parseError } from './problem'

const config = { headers: {} } as InternalAxiosRequestConfig
const httpError = (status: number, data: unknown) =>
  new AxiosError('x', String(status), config, null, { status, data, statusText: '', headers: {}, config })

describe('parseError', () => {
  it('maps ProblemDetails field errors to the first message per field', () => {
    const parsed = parseError(httpError(400, { title: 'Validation failed', errors: { email: ['Bad email', 'Too long'], password: ['Short'] } }))
    expect(parsed.fields).toEqual({ email: 'Bad email', password: 'Short' })
    expect(parsed.message).toBe('Please fix the highlighted fields.')
  })

  it('uses the problem detail when there are no field errors', () => {
    expect(parseError(httpError(403, { title: 'Forbidden', detail: 'Only the household owner can do this.' })).message)
      .toBe('Only the household owner can do this.')
  })

  it('explains rate limiting and lost connections in plain words', () => {
    expect(parseError(httpError(429, '')).message).toMatch(/Too many attempts/)
    expect(parseError(new AxiosError('Network Error', 'ERR_NETWORK', config)).message).toMatch(/Cannot reach T-Track/)
  })
})
