/** Keypad input kept as text: no arithmetic on money on the phone, the server rounds (CONVENTIONS Rule 1). */
export function pressKey(amount: string, key: string): string {
  if (key === '⌫') return amount.slice(0, -1)
  if (key === '.') return amount.includes('.') ? amount : `${amount || '0'}.`
  if (amount === '0') return key
  const [whole, cents] = amount.split('.')
  if (cents !== undefined) return cents.length >= 2 ? amount : amount + key
  return whole!.length >= 10 ? amount : amount + key
}
