import table from './bs-calendar.json'

/**
 * Bikram Sambat <-> AD, display only (CONVENTIONS Rule 6). Same algorithm and the same table as
 * TTrack.NepaliCalendar/BikramSambat.cs: a day count from BS 2000-01-01 = AD 1943-04-13.
 * bs-calendar.json is a synced copy (npm run sync:bs-calendar); a drift test keeps it equal to the source.
 */

export interface BsDate {
  year: number
  month: number // 1 = Baisakh .. 12 = Chaitra
  day: number
}

export const BS_MONTHS = [
  'Baisakh', 'Jestha', 'Asar', 'Shrawan', 'Bhadra', 'Asoj',
  'Kartik', 'Mangsir', 'Poush', 'Magh', 'Falgun', 'Chaitra',
] as const

const rows = table as number[][]
const years = new Map<number, number[]>(rows.map((r) => [r[0]!, r.slice(1)]))
const firstYear = rows[0]![0]!
const lastYear = rows[rows.length - 1]![0]!
const DAY_MS = 86_400_000
const anchorDay = Date.UTC(1943, 3, 13) / DAY_MS

/** Days since 1970-01-01 for a calendar date, ignoring time zones. */
function dayNumber(year: number, month: number, day: number): number {
  return Date.UTC(year, month - 1, day) / DAY_MS
}

function sum(xs: number[]): number {
  return xs.reduce((a, b) => a + b, 0)
}

const PLAIN_DATE = /^\d{4}-\d{2}-\d{2}$/

/**
 * The calendar day a value falls on for the person looking at it.
 * - A plain date "2026-11-30" (transaction dates, CONVENTIONS Rule 6) is that day, as written.
 * - A timestamp "2026-11-30T20:00:00Z" (joinedAt, createdAt) or a Date is converted to local time first —
 *   20:00 UTC is already 1 Dec in Kathmandu. Taking the first 10 characters would show the UTC day.
 */
export function localYmd(value: string | Date): [number, number, number] {
  if (typeof value === 'string' && PLAIN_DATE.test(value)) {
    const [y, m, d] = value.split('-').map(Number)
    return [y!, m!, d!]
  }
  const date = typeof value === 'string' ? new Date(value) : value
  return [date.getFullYear(), date.getMonth() + 1, date.getDate()]
}

/** AD day (plain date, timestamp or Date — see localYmd) -> BS date; null outside the table. */
export function toBs(ad: string | Date): BsDate | null {
  const [y, m, d] = localYmd(ad)
  let remaining = dayNumber(y, m, d) - anchorDay
  if (remaining < 0) return null

  for (let year = firstYear; year <= lastYear; year++) {
    const months = years.get(year)!
    const total = sum(months)
    if (remaining >= total) {
      remaining -= total
      continue
    }
    for (let i = 0; i < 12; i++) {
      if (remaining < months[i]!) return { year, month: i + 1, day: remaining + 1 }
      remaining -= months[i]!
    }
  }
  return null
}

/** BS date -> "YYYY-MM-DD" AD; null if not a real BS date in the table. */
export function toAd(bs: BsDate): string | null {
  const months = years.get(bs.year)
  if (!months || bs.month < 1 || bs.month > 12 || bs.day < 1 || bs.day > months[bs.month - 1]!) return null
  let days = 0
  for (let year = firstYear; year < bs.year; year++) days += sum(years.get(year)!)
  days += sum(months.slice(0, bs.month - 1)) + bs.day - 1
  return new Date((anchorDay + days) * DAY_MS).toISOString().slice(0, 10)
}

export function formatBs(bs: BsDate): string {
  return `${bs.day} ${BS_MONTHS[bs.month - 1]} ${bs.year}`
}
