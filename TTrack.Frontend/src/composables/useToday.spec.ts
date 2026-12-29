import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope, nextTick, watch } from 'vue'
import { toYmd } from '@/utils/dates'
import { useToday } from './useToday'

describe('useToday', () => {
  beforeEach(() => vi.useFakeTimers({ now: new Date(2026, 11, 31, 23, 58) }))
  afterEach(() => vi.useRealTimers())

  it('moves on at midnight, and only then', async () => {
    const scope = effectScope()
    const changed = vi.fn()
    const today = scope.run(() => {
      const t = useToday()
      watch(t, changed)
      return t
    })!

    vi.advanceTimersByTime(60_000)
    await nextTick()
    expect(changed).not.toHaveBeenCalled()

    vi.advanceTimersByTime(120_000)
    await nextTick()
    expect(changed).toHaveBeenCalledOnce()
    expect(toYmd(today.value)).toBe('2027-01-01')
    scope.stop()
    expect(vi.getTimerCount()).toBe(0)
  })

  it('catches up when the tab is opened again after sleeping', () => {
    const scope = effectScope()
    const today = scope.run(() => useToday())!
    vi.setSystemTime(new Date(2027, 0, 2, 9))
    document.dispatchEvent(new Event('visibilitychange'))
    expect(toYmd(today.value)).toBe('2027-01-02')
    scope.stop()
  })
})
