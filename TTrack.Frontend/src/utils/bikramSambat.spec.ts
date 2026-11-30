import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
import { formatBs, localYmd, toAd, toBs } from './bikramSambat'

describe('bikramSambat', () => {
  it.each([
    ['2025-04-14', { year: 2082, month: 1, day: 1 }], // Nepali New Year 2082
    ['2024-04-13', { year: 2081, month: 1, day: 1 }],
    ['1943-04-13', { year: 2000, month: 1, day: 1 }], // table anchor
  ])('%s is BS %o, both ways', (ad, bs) => {
    expect(toBs(ad)).toEqual(bs)
    expect(toAd(bs)).toBe(ad)
  })

  it('round-trips every day of 2070-2090 BS', () => {
    const start = Date.UTC(2013, 3, 14)
    for (let i = 0; i < 365 * 20; i++) {
      const ad = new Date(start + i * 86_400_000).toISOString().slice(0, 10)
      const bs = toBs(ad)!
      expect(toAd(bs)).toBe(ad)
    }
  })

  it('takes a Date as its local calendar day, not UTC', () => {
    expect(toBs(new Date(2025, 3, 14, 23, 30))).toEqual({ year: 2082, month: 1, day: 1 })
  })

  it('uses the LOCAL day of a timestamp, not its UTC day (review finding)', () => {
    // A local-time timestamp late in the evening stays on that day in every time zone…
    expect(toBs('2025-04-14T23:30:00')).toEqual({ year: 2082, month: 1, day: 1 })
    // …and a UTC timestamp lands on whatever day it is here (20:00Z = next day in Kathmandu, same day in UTC).
    const ts = '2025-04-13T20:00:00Z'
    expect(toBs(ts)).toEqual(toBs(new Date(ts)))
    expect(localYmd(ts)).toEqual([new Date(ts).getFullYear(), new Date(ts).getMonth() + 1, new Date(ts).getDate()])
  })

  it('keeps a plain date as written', () => {
    expect(localYmd('2025-04-14')).toEqual([2025, 4, 14])
  })

  it('returns null outside the table instead of guessing', () => {
    expect(toBs('1900-01-01')).toBeNull()
    expect(toAd({ year: 2082, month: 1, day: 33 })).toBeNull()
    expect(toAd({ year: 2200, month: 1, day: 1 })).toBeNull()
  })

  it('formats as day month-name year', () => {
    expect(formatBs({ year: 2083, month: 8, day: 14 })).toBe('14 Mangsir 2083')
  })
})

describe('bs-calendar.json drift', () => {
  it('matches the source table in TTrack.NepaliCalendar (run npm run sync:bs-calendar if not)', () => {
    const read = (rel: string) => readFileSync(fileURLToPath(new URL(rel, import.meta.url)), 'utf8').replace(/\s/g, '')
    expect(read('./bs-calendar.json')).toBe(read('../../../TTrack.NepaliCalendar/Data/bs-calendar.json'))
  })
})
