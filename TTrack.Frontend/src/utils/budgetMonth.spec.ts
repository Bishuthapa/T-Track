import { describe, expect, it } from 'vitest'
import { periodRange } from './dates'
import { previousRange } from './reports'

describe('budget month from a salary day', () => {
  it.each([
    [new Date(2026, 11, 25), '2026-12-25', '2027-01-24'], // on the day itself
    [new Date(2026, 11, 24), '2026-11-25', '2026-12-24'], // the day before it
    [new Date(2027, 0, 3), '2026-12-25', '2027-01-24'], // across the new year
  ])('%s', (today, from, to) => {
    expect(periodRange('budgetMonth', today, 25)).toEqual({ from, to })
  })

  it('compares with the budget month before, February included', () => {
    expect(previousRange('budgetMonth', new Date(2027, 2, 10), 25)).toEqual({ from: '2027-01-25', to: '2027-02-24' })
  })

  it('is the calendar month when it starts on the 1st', () => {
    expect(periodRange('budgetMonth', new Date(2027, 1, 14), 1)).toEqual({ from: '2027-02-01', to: '2027-02-28' })
  })
})
