/** How a budget bar reads: amber from 80% of the limit, red once it is used up (BUDGETS, Screens). Display only. */
export function budgetState(spent: number, limit: number): { percent: number; tone: 'ok' | 'near' | 'over' } {
  if (limit <= 0) return { percent: spent > 0 || limit < 0 ? 100 : 0, tone: spent > 0 || limit < 0 ? 'over' : 'ok' }
  const ratio = spent / limit
  return { percent: Math.min(100, Math.round(ratio * 100)), tone: ratio >= 1 ? 'over' : ratio >= 0.8 ? 'near' : 'ok' }
}
