import { describe, expect, it } from 'vitest'
import { groupAmount, pressKey } from './amount'

const type = (keys: string) => [...keys].reduce(pressKey, '')

describe('amount keypad', () => {
  it('stops at two decimals and one point', () => expect(type('12.3.45')).toBe('12.34'))
  it('has no leading zeros', () => expect(type('007')).toBe('7'))
  it('starts a fraction with 0', () => expect(type('.5')).toBe('0.5'))
  it('deletes the last key', () => expect(type('45⌫')).toBe('4'))
  it('groups in lakhs without touching the decimals', () => {
    expect(['', '1500000', '1234.', '0.50'].map(groupAmount)).toEqual(['0', '15,00,000', '1,234.', '0.50'])
  })
})
