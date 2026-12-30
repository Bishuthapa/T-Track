import type { Category, CategoryTotal, DayTotal } from '@/api/types'
import { BS_MONTHS, toAd, toBs, type BsDate } from './bikramSambat'
import { fromYmd, periodRange, toYmd, type Period } from './dates'

/** Display only (CONVENTIONS Rule 1): added in paisa so 0.1 + 0.2 stays 0.3. Nothing here is saved. */
export const addMoney = (values: number[]) => values.reduce((sum, v) => sum + Math.round(v * 100), 0) / 100

export interface CategorySlice {
  id: number
  name: string
  color?: string | null
  icon?: string | null
  total: number
  /** Its subcategories' share of the total, largest first; empty when everything is on the parent itself. */
  children: { id: number; name: string; total: number }[]
}

/** Totals by top-level category, subcategories rolled into their parent, largest first. */
export function rollUp(totals: CategoryTotal[], categories: Category[]): CategorySlice[] {
  const byId = new Map(categories.map((c) => [c.id, c]))
  const groups = new Map<number, CategoryTotal[]>()
  for (const t of totals) {
    const top = byId.get(t.categoryId)?.parentId ?? t.categoryId
    groups.set(top, [...(groups.get(top) ?? []), t])
  }
  const name = (id: number) => byId.get(id)?.name ?? 'Other'
  return [...groups]
    .map(([id, rows]) => ({
      id,
      name: name(id),
      color: byId.get(id)?.color,
      icon: byId.get(id)?.icon,
      total: addMoney(rows.map((r) => r.total)),
      children: rows.some((r) => r.categoryId !== id)
        ? rows.map((r) => ({ id: r.categoryId, name: r.categoryId === id ? `${name(id)} (general)` : name(r.categoryId), total: r.total }))
            .sort((a, b) => b.total - a.total)
        : [],
    }))
    .sort((a, b) => b.total - a.total)
}

export interface MonthFlow {
  label: string
  from: string
  to: string
  income: number
  expense: number
}

/** The last `count` months up to and including today's, oldest first, in AD or BS months. Empty months stay. */
export function lastMonths(today: Date, calendar: 'AD' | 'BS', count = 12): Omit<MonthFlow, 'income' | 'expense'>[] {
  const months: Omit<MonthFlow, 'income' | 'expense'>[] = []
  const bs = calendar === 'BS' ? toBs(today) : null
  for (let back = count - 1; back >= 0; back--) {
    if (bs) {
      const index = bs.year * 12 + (bs.month - 1) - back
      const month: BsDate = { year: Math.floor(index / 12), month: (index % 12) + 1, day: 1 }
      const next = index + 1
      const from = toAd(month)
      const following = toAd({ year: Math.floor(next / 12), month: (next % 12) + 1, day: 1 })
      if (!from || !following) continue
      const last = fromYmd(following)
      last.setDate(last.getDate() - 1)
      months.push({ label: `${BS_MONTHS[month.month - 1]} ${month.year}`, from, to: toYmd(last) })
    } else {
      const first = new Date(today.getFullYear(), today.getMonth() - back, 1)
      months.push({
        label: first.toLocaleDateString('en-GB', { month: 'short', year: 'numeric' }),
        from: toYmd(first),
        to: toYmd(new Date(first.getFullYear(), first.getMonth() + 1, 0)),
      })
    }
  }
  return months
}

export function monthlyFlow(days: DayTotal[], months: Omit<MonthFlow, 'income' | 'expense'>[]): MonthFlow[] {
  return months.map((m) => {
    // Plain "YYYY-MM-DD" strings sort like the dates they name.
    const inside = days.filter((d) => d.date >= m.from && d.date <= m.to)
    return { ...m, income: addMoney(inside.map((d) => d.income)), expense: addMoney(inside.map((d) => d.expense)) }
  })
}

/** The month before a month-long preset, to compare with; undefined for the others. */
export function previousRange(period: Period, today: Date, startDay = 1): { from: string; to: string } | undefined {
  if (period !== 'thisMonth' && period !== 'lastMonth' && period !== 'thisBsMonth' && period !== 'budgetMonth') return undefined
  const current = periodRange(period, today, startDay).from
  if (!current) return undefined
  const dayBefore = fromYmd(current)
  dayBefore.setDate(dayBefore.getDate() - 1)
  const range = periodRange(period === 'lastMonth' ? 'thisMonth' : period, dayBefore, startDay)
  return range.from && range.to ? { from: range.from, to: range.to } : undefined
}
