/** Display only (CONVENTIONS Rule 1): saved amounts always come back from the server. Lakh grouping: 1,00,000.00. */
const formatter = new Intl.NumberFormat('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export function currencySymbol(currency: string): string {
  return currency === 'NPR' ? 'Rs' : currency
}

export function formatMoney(amount: number, currency: string): string {
  const text = `${currencySymbol(currency)} ${formatter.format(Math.abs(amount))}`
  return amount < 0 ? `−${text}` : text
}
