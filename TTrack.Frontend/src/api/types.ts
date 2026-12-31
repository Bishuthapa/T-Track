// Mirrors the API DTOs (TTrack.API/Platform/**/*Dtos.cs). Enums travel as strings.

export type MemberRole = 'Owner' | 'Member'
export type BudgetMonthMode = 'AdMonth' | 'BsMonth' | 'FromDay'
export type CalendarDisplay = 'Both' | 'AD' | 'BS'
export type ThemePreference = 'System' | 'Light' | 'Dark'
export type ReportScope = 'Household' | 'Me'

export interface Me {
  userId: string
  email: string
  displayName: string
  householdId: number
  householdName: string
  role: MemberRole
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: Me
}

export interface RegistrationStatus {
  householdExists: boolean
  openRegistration: boolean
}

export interface RegisterRequest {
  email: string
  password: string
  displayName: string
  inviteCode?: string | null
  householdName?: string | null
}

export interface Member {
  userId: string
  displayName: string
  email: string
  role: MemberRole
  isActive: boolean
  joinedAt: string
}

export interface Household {
  id: number
  name: string
  members: Member[]
}

export interface HouseholdSettings {
  homeCurrency: string
  timeZone: string
  budgetMonthMode: BudgetMonthMode
  budgetMonthStartDay: number | null
  includeLoansInNetWorth: boolean
}

export interface CreatedInvite {
  id: number
  code: string
  expiresAt: string
}

export interface Invite {
  id: number
  createdAt: string
  expiresAt: string
}

export interface UserSettings {
  calendarDisplay: CalendarDisplay
  theme: ThemePreference
  defaultReportScope: ReportScope
}

/** RFC 7807 ProblemDetails, with field errors on 400. */
export interface Problem {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}

// ---- Money (Phase 1) ----

export type AccountType = 'Cash' | 'Bank' | 'DigitalWallet' | 'CreditCard' | 'Loan' | 'Other'
export type Visibility = 'Shared' | 'Private'
export type CategoryKind = 'Income' | 'Expense'
export type TransactionType = 'Income' | 'Expense' | 'Transfer' | 'Adjustment'
export type AdjustmentDirection = 'Increase' | 'Decrease'

export interface SaveAccount {
  name: string
  type: AccountType
  institution: string | null
  currency: string
  /** A debt is negative. */
  openingBalance: number
  openingDate: string
  includeInNetWorth: boolean
  visibility: Visibility
  confirmShare?: boolean
}

export interface Account extends Omit<SaveAccount, 'confirmShare'> {
  id: number
  isArchived: boolean
  ownerName: string
  isMine: boolean
  canManage: boolean
  balance: number
}

export interface AccountDetail {
  account: Account
  monthIn: number
  monthOut: number
  /** False once it ever had an entry, deleted ones included: then it can only be archived. */
  canDelete: boolean
}

export interface NetWorth {
  currency: string
  total: number
  owned: number
  owed: number
  otherCurrencies: { currency: string; total: number }[]
  /** Opening balances of accounts opened after the asked date: not a gain, so left out of a change. */
  openedSince: number
}

export type BudgetScope = 'Household' | 'Personal'

export interface BudgetLine {
  categoryId: number
  limit: number
  rollover: boolean
  carried: number
  spent: number
  left: number
}

export interface Budget {
  currency: string
  from: string
  to: string
  exists: boolean
  canEdit: boolean
  canCopy: boolean
  cap: number | null
  limit: number
  spent: number
  left: number
  totalSpent: number
  lines: BudgetLine[]
  unbudgeted: { categoryId: number; total: number }[]
}

export interface SaveBudget {
  cap: number | null
  lines: { categoryId: number; limit: number; rollover: boolean }[]
}

export interface Category {
  id: number
  name: string
  kind: CategoryKind
  parentId: number | null
  isArchived: boolean
  /** Used by the app itself (transfer fees): can be renamed, not archived or merged away. */
  isProtected: boolean
  /** Entries I can see. */
  entryCount: number
  /** "#rrggbb" */
  color?: string | null
  /** A PrimeIcons class, e.g. "pi-car". */
  icon?: string | null
}

export interface SaveEntry {
  type: TransactionType
  date: string
  amount: number
  accountId: number
  toAccountId?: number | null
  toAmount?: number | null
  categoryId?: number | null
  payee?: string | null
  note?: string | null
  adjustmentDirection?: AdjustmentDirection | null
  feeAmount?: number | null
  tags?: string[]
  clientRequestId?: string
}

/** One entry as I may see it. isPartlyHidden: one side is someone else's private account, so its name is null. */
export interface Entry {
  id: number
  type: TransactionType
  date: string
  amount: number
  currency: string
  accountId: number | null
  accountName: string | null
  toAccountId: number | null
  toAccountName: string | null
  toAmount: number | null
  toCurrency: string | null
  categoryId: number | null
  categoryName: string | null
  payee: string | null
  note: string | null
  adjustmentDirection: AdjustmentDirection | null
  feeAmount: number | null
  feeForTransactionId: number | null
  addedBy: string
  isPartlyHidden: boolean
  canEdit: boolean
  tags: string[]
}

export interface EntryList {
  items: Entry[]
  total: number
  sumIncome: number
  sumExpense: number
  currency: string
}

export interface LedgerPage {
  items: { entry: Entry; signedAmount: number; balance: number }[]
  total: number
}

export interface EntryFilter {
  tag?: string | null
  from?: string
  to?: string
  accountId?: number | null
  categoryId?: number | null
  type?: TransactionType | null
  q?: string
  /** Me = only entries touching an account I own. */
  scope?: ReportScope
  /** Leave out accounts that don't count in net worth. */
  netWorthOnly?: boolean
  page?: number
  pageSize?: number
}

export interface PayeeSuggestion {
  name: string
  type: TransactionType
  categoryId: number | null
}

export interface CategoryTotal {
  categoryId: number
  total: number
}

export interface DayTotal {
  date: string
  income: number
  expense: number
}

/** Home currency only; transfers and corrections are not in it. */
export interface Report {
  currency: string
  income: number
  expense: number
  incomeByCategory: CategoryTotal[]
  expenseByCategory: CategoryTotal[]
  days: DayTotal[]
  /** Spending from Shared accounts, by who added it. */
  sharedByMember: NameTotal[]
  topPayees: NameTotal[]
  /** An entry with two tags counts under both. */
  spendingByTag: NameTotal[]
  /** Balance corrections, signed. */
  adjustments: number
}

export interface NameTotal {
  name: string
  total: number
}
