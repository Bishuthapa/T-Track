import { describe, expect, it } from 'vitest'
import { dailyExpense, niceMax, ringPath } from './charts'

describe('charts', () => {
  it('fills the days without spending with zero', () => {
    const days = [{ date: '2026-12-02', income: 9, expense: 5 }]
    expect(dailyExpense(days, '2026-12-01', '2026-12-03')).toEqual([0, 5, 0])
  })

  it('rounds the top of the axis up', () => {
    expect([niceMax(0), niceMax(730), niceMax(2100), niceMax(5000)]).toEqual([100, 1000, 2500, 5000])
  })

  it('still draws a ring that is one whole slice', () => {
    const [start, end] = ringPath(0, 1).split(' A ')
    expect(end).not.toContain(start!.replace('M ', ''))
  })
})
