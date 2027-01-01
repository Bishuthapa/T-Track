import { describe, expect, it } from 'vitest'
import { budgetState } from './budgets'

describe('budgetState', () => {
  it('turns amber at 80% and red at 100%', () => {
    expect([79, 80, 99.99, 100, 140].map((spent) => budgetState(spent, 100).tone)).toEqual(['ok', 'near', 'near', 'over', 'over'])
    expect(budgetState(140, 100).percent).toBe(100)
  })

  it('counts an overspent carry as used up, and an empty line as untouched', () => {
    expect(budgetState(0, -50)).toEqual({ percent: 100, tone: 'over' })
    expect(budgetState(0, 0)).toEqual({ percent: 0, tone: 'ok' })
  })
})
