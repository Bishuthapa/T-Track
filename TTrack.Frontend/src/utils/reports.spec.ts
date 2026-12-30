import { describe, expect, it } from 'vitest'
import type { Category } from '@/api/types'
import { periodRange } from './dates'
import { addMoney, lastMonths, monthlyFlow, previousRange, rollUp } from './reports'

const category = (id: number, name: string, parentId: number | null = null): Category =>
  ({ id, name, parentId, kind: 'Expense', isArchived: false, isProtected: false, entryCount: 0 })

describe('reports', () => {
  it('adds money without floating-point crumbs', () => {
    expect(addMoney([0.1, 0.2])).toBe(0.3)
  })

  it('rolls subcategories into their parent, largest first', () => {
    const cats = [category(1, 'Food'), category(2, 'Groceries', 1), category(3, 'Rent')]
    const slices = rollUp([{ categoryId: 3, total: 50 }, { categoryId: 2, total: 40 }, { categoryId: 1, total: 20 }], cats)
    expect(slices.map((s) => [s.name, s.total])).toEqual([['Food', 60], ['Rent', 50]])
    expect(slices[0]!.children.map((c) => c.name)).toEqual(['Groceries', 'Food (general)'])
    expect(slices[1]!.children).toEqual([])
  })

  it('lists twelve months, empty ones too, and sums each day into its month', () => {
    const months = lastMonths(new Date(2026, 11, 30), 'AD')
    expect(months).toHaveLength(12)
    expect([months[0]!.from, months[11]!.to]).toEqual(['2026-01-01', '2026-12-31'])
    const flow = monthlyFlow([{ date: '2026-12-01', income: 5, expense: 2 }, { date: '2026-12-31', income: 1, expense: 0 }], months)
    expect(flow[11]).toMatchObject({ income: 6, expense: 2 })
    expect(flow[10]).toMatchObject({ income: 0, expense: 0 })
  })

  it('uses whole BS months that follow each other without gaps', () => {
    const months = lastMonths(new Date(2026, 11, 30), 'BS')
    expect(months).toHaveLength(12)
    expect(months[11]!.label).toBe('Poush 2083')
    months.slice(1).forEach((m, i) => {
      const next = new Date(months[i]!.to)
      next.setDate(next.getDate() + 1)
      expect(next.toISOString().slice(0, 10)).toBe(m.from)
    })
  })

  it('filters a BS month as exactly its AD days', () => {
    // Mangsir 2083: 17 November to 15 December 2026.
    expect(periodRange('thisBsMonth', new Date(2026, 11, 1))).toEqual({ from: '2026-11-17', to: '2026-12-15' })
  })

  it('compares a month with the one before it', () => {
    const today = new Date(2026, 0, 15)
    expect(previousRange('thisMonth', today)).toEqual({ from: '2025-12-01', to: '2025-12-31' })
    expect(previousRange('lastMonth', today)).toEqual({ from: '2025-11-01', to: '2025-11-30' })
    expect(previousRange('custom', today)).toBeUndefined()
  })
})
