import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

const waiting: ((data: unknown) => void)[] = []
vi.mock('@/api/client', () => ({
  api: { get: () => new Promise((resolve) => waiting.push((data) => resolve({ data }))), post: async () => ({}) },
}))

const { useMoney } = await import('./money')

/** Answers the three requests of one load() with accounts under this name. */
const answer = (name: string) => waiting.splice(0, 3).forEach((resolve) => resolve([{ name }]))

beforeEach(() => {
  setActivePinia(createPinia())
  waiting.length = 0
})

describe('mobile money store', () => {
  it('drops an answer that arrives after sign-out', async () => {
    const money = useMoney()
    const load = money.load()
    money.clear()
    answer('Private savings')
    await load
    expect(money.accounts).toEqual([])
    expect(money.loading).toBe(false)
  })

  it('keeps the newest answer when an older one arrives last', async () => {
    const money = useMoney()
    const old = money.load()
    const stale = waiting.splice(0, 3)
    const fresh = money.load()
    answer('New')
    await fresh
    stale.forEach((resolve) => resolve([{ name: 'Old' }]))
    await old
    expect(money.accounts).toEqual([{ name: 'New' }])
  })
})
