import { toAd, toBs } from './bikramSambat'

/** A Date's own calendar day as "YYYY-MM-DD" — what the API stores. (toISOString would give the UTC day.) */
export function toYmd(date: Date): string {
  const two = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`
}

/** "YYYY-MM-DD" as local midnight, for date pickers. */
export function fromYmd(ymd: string): Date {
  const [y, m, d] = ymd.split('-').map(Number)
  return new Date(y!, m! - 1, d!)
}

export type Period = 'thisMonth' | 'lastMonth' | 'thisBsMonth' | 'all' | 'custom'

export const PERIODS: { label: string; value: Period }[] = [
  { label: 'This month', value: 'thisMonth' },
  { label: 'Last month', value: 'lastMonth' },
  { label: 'This BS month', value: 'thisBsMonth' },
  { label: 'All time', value: 'all' },
  { label: 'Choose dates', value: 'custom' },
]

/** First and last day of a preset; both undefined for "all" and "custom". */
export function periodRange(period: Period, today: Date): { from?: string; to?: string } {
  const [y, m] = [today.getFullYear(), today.getMonth()]
  if (period === 'thisMonth') return { from: toYmd(new Date(y, m, 1)), to: toYmd(new Date(y, m + 1, 0)) }
  if (period === 'lastMonth') return { from: toYmd(new Date(y, m - 1, 1)), to: toYmd(new Date(y, m, 0)) }
  if (period === 'thisBsMonth') {
    const bs = toBs(today)
    if (!bs) return {}
    const from = toAd({ ...bs, day: 1 })
    const next = toAd(bs.month === 12 ? { year: bs.year + 1, month: 1, day: 1 } : { year: bs.year, month: bs.month + 1, day: 1 })
    if (!from || !next) return {}
    const last = fromYmd(next)
    last.setDate(last.getDate() - 1)
    return { from, to: toYmd(last) }
  }
  return {}
}
