import { AxiosError, type AxiosResponse } from 'axios'
import { expect, it } from 'vitest'
import { errorText, signInErrorText } from './errors'

const failed = (status: number, data: unknown = {}) =>
  new AxiosError('no', undefined, undefined, {}, { status, data } as AxiosResponse)

it('says home is unreachable when there is no answer, or only the proxy answers', () => {
  expect(errorText(new AxiosError('Network Error'))).toContain('Cannot reach T-Track')
  expect(errorText(failed(502))).toContain('Cannot reach T-Track')
})

it("shows the server's own reason", () => {
  expect(errorText(failed(400, { errors: { amount: ['Too large.'] } }))).toBe('Too large.')
})

it('tells a wrong address from a refused sign-in', () => {
  expect(signInErrorText(failed(401, { title: 'Unauthorized' }))).toContain('No app sign-in')
  expect(signInErrorText(failed(401, { title: 'Unauthorized', detail: 'This account has been deactivated.' }))).toBe('This account has been deactivated.')
})
