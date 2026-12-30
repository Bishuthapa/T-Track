import type { DayTotal } from '@/api/types'
import { fromYmd, toYmd } from './dates'

/** A ring segment from `start` to `end`, both as a share of the full turn (0 = twelve o'clock), in a 100x100 box. */
export function ringPath(start: number, end: number, outer = 50, inner = 32): string {
  // An arc that ends where it began draws nothing, so a whole ring is cut just short of closing.
  const stop = Math.min(end, start + 0.9999)
  const point = (share: number, r: number) =>
    `${(50 + r * Math.sin(share * 2 * Math.PI)).toFixed(3)} ${(50 - r * Math.cos(share * 2 * Math.PI)).toFixed(3)}`
  const large = stop - start > 0.5 ? 1 : 0
  return `M ${point(start, outer)} A ${outer} ${outer} 0 ${large} 1 ${point(stop, outer)} L ${point(stop, inner)} A ${inner} ${inner} 0 ${large} 0 ${point(start, inner)} Z`
}

/** Spending for every day from `from` to `to`, days without any as zero. */
export function dailyExpense(days: DayTotal[], from: string, to: string): number[] {
  const spent = new Map(days.map((d) => [d.date, d.expense]))
  const out: number[] = []
  for (const day = fromYmd(from); toYmd(day) <= to; day.setDate(day.getDate() + 1)) out.push(spent.get(toYmd(day)) ?? 0)
  return out
}

/** A round number at or above the largest value, for the top of the axis. */
export function niceMax(value: number): number {
  if (value <= 0) return 100
  const step = 10 ** Math.floor(Math.log10(value))
  return [1, 2, 2.5, 5, 10].map((m) => m * step).find((n) => n >= value)!
}
