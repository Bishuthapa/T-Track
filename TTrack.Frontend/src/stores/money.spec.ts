import { AxiosError, type AxiosAdapter, type InternalAxiosRequestConfig } from 'axios'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, setSession } from '@/api/client'
import { useRequestId } from '@/composables/useRequestId'
import { lastPageStart } from '@/utils/paging'
import { useMoneyStore } from './money'

const ok = (config: InternalAxiosRequestConfig, data: unknown) => ({ data, status: 200, statusText: 'OK', headers: {}, config })

/** Regression tests for the FULL review of Phase 1 (Round 3). */
describe('money store', () => {
  let original: typeof api.defaults.adapter
  /** Each GET /accounts waits here until the test answers it. */
  let pending: ((accounts: unknown[]) => void)[]
  let failCategories: boolean

  beforeEach(() => {
    setActivePinia(createPinia())
    original = api.defaults.adapter
    pending = []
    failCategories = false
    const adapter: AxiosAdapter = (config) => {
      if (config.url === '/categories') return failCategories ? Promise.reject(new AxiosError('Network Error', 'ERR_NETWORK', config)) : Promise.resolve(ok(config, []))
      return new Promise((resolve) => pending.push((accounts) => resolve(ok(config, accounts))))
    }
    api.defaults.adapter = adapter
  })
  afterEach(() => {
    api.defaults.adapter = original
  })

  it('drops an answer that arrives after its person signed out', async () => {
    const money = useMoneyStore()
    const sitas = money.load()
    await vi.waitFor(() => expect(pending).toHaveLength(1))
    setSession(null) // Sita signs out
    const rams = money.load() // Ram signs in
    await vi.waitFor(() => expect(pending).toHaveLength(2))

    pending[1]!([{ id: 2, name: 'Ram cash' }])
    await rams
    pending[0]!([{ id: 1, name: 'Sita savings' }]) // her slow answer comes last
    await sitas

    expect(money.accounts.map((a) => a.name)).toEqual(['Ram cash'])
  })

  it('keeps the newer categories when a slower load answers after them', async () => {
    const money = useMoneyStore()
    const answers: ((list: unknown[]) => void)[] = []
    api.defaults.adapter = (config) =>
      config.url === '/categories'
        ? new Promise((resolve) => answers.push((list) => resolve(ok(config, list))))
        : Promise.resolve(ok(config, []))

    const slow = money.load()
    await vi.waitFor(() => expect(answers).toHaveLength(1))
    const fresh = money.reloadCategories()
    await vi.waitFor(() => expect(answers).toHaveLength(2))
    answers[1]!([{ id: 2, name: 'New' }])
    await fresh
    answers[0]!([{ id: 1, name: 'Old' }])
    await slow

    expect(money.categories.map((c) => c.name)).toEqual(['New'])
  })

  it('reports a failed load and recovers on retry', async () => {
    const money = useMoneyStore()
    failCategories = true
    const first = money.load()
    await vi.waitFor(() => expect(pending).toHaveLength(1))
    pending[0]!([])
    await first
    expect(money.loaded).toBe(false)
    expect(money.loadError).toMatch(/Cannot reach T-Track/)

    failCategories = false
    const retry = money.load()
    await vi.waitFor(() => expect(pending).toHaveLength(2))
    pending[1]!([])
    await retry
    expect(money.loaded).toBe(true)
    expect(money.loadError).toBe('')
  })
})

describe('useRequestId', () => {
  it('repeats the id only for the same content in the same open form', () => {
    const { idFor, reset } = useRequestId()
    const first = idFor('tea 50')
    expect(first).toBeTruthy()
    expect(idFor('tea 50')).toBe(first)
    expect(idFor('tea 60')).not.toBe(first)

    const before = idFor('tea 50')
    reset() // the form is opened again: a second tea, not a retry
    expect(idFor('tea 50')).not.toBe(before)
  })
})

describe('lastPageStart', () => {
  it.each([
    [0, 50, 50, 0], // 51 entries, the one on page 2 was deleted
    [0, 101, 50, 100],
    [0, 0, 50, null], // really empty
    [3, 53, 50, null], // the page is fine
  ])('%d items of %d, %d a page -> %s', (items, total, size, expected) => {
    expect(lastPageStart(items, total, size)).toBe(expected)
  })
})
