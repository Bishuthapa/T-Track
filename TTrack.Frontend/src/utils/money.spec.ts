import { describe, expect, it } from 'vitest'
import { fromYmd, periodRange, toYmd } from './dates'
import { formatMoney } from './money'

describe('formatMoney', () => {
  it.each([
    [100000, 'NPR', 'Rs 1,00,000.00'],
    [-1234.5, 'NPR', '−Rs 1,234.50'],
    [0, 'NPR', 'Rs 0.00'],
    [200, 'USD', 'USD 200.00'],
  ])('%d %s -> %s', (amount, currency, text) => {
    expect(formatMoney(amount, currency)).toBe(text)
  })
})

describe('dates', () => {
  it('keeps the local calendar day both ways, even late in the evening', () => {
    expect(toYmd(new Date(2026, 11, 29, 23, 59))).toBe('2026-12-29')
    expect(toYmd(fromYmd('2026-01-01'))).toBe('2026-01-01')
  })

  it('gives whole AD months, across a year end and in February', () => {
    expect(periodRange('thisMonth', new Date(2028, 1, 10))).toEqual({ from: '2028-02-01', to: '2028-02-29' })
    expect(periodRange('lastMonth', new Date(2027, 0, 31))).toEqual({ from: '2026-12-01', to: '2026-12-31' })
  })

  it('gives whole BS months, including Chaitra into the new year', () => {
    // Baisakh 2082 started on 14 April 2025, so Chaitra 2081 ended on the 13th.
    expect(periodRange('thisBsMonth', new Date(2025, 3, 13)).to).toBe('2025-04-13')
    expect(periodRange('thisBsMonth', new Date(2025, 3, 14)).from).toBe('2025-04-14')
  })

  it('has no limits for all time', () => {
    expect(periodRange('all', new Date())).toEqual({})
  })
})
