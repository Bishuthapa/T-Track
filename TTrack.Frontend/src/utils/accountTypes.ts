import type { AccountType } from '@/api/types'

export const ACCOUNT_TYPES: { value: AccountType; label: string; plural: string; icon: string; owed: boolean }[] = [
  { value: 'Cash', label: 'Cash', plural: 'Cash', icon: 'pi pi-money-bill', owed: false },
  { value: 'Bank', label: 'Bank account', plural: 'Bank accounts', icon: 'pi pi-building-columns', owed: false },
  { value: 'DigitalWallet', label: 'Digital wallet (eSewa, Khalti…)', plural: 'Digital wallets', icon: 'pi pi-mobile', owed: false },
  { value: 'CreditCard', label: 'Credit card', plural: 'Credit cards', icon: 'pi pi-credit-card', owed: true },
  { value: 'Loan', label: 'Loan', plural: 'Loans', icon: 'pi pi-file', owed: true },
  { value: 'Other', label: 'Other', plural: 'Other', icon: 'pi pi-wallet', owed: false },
]

export const accountType = (type: AccountType) => ACCOUNT_TYPES.find((t) => t.value === type)!
