import { api } from './client'
import type {
  Account, AccountDetail, Budget, BudgetScope, Category, CategoryKind, Entry, EntryFilter, EntryList, LedgerPage, NetWorth, PayeeSuggestion, Report, ReportScope, SaveAccount, SaveBudget, SaveEntry,
} from './types'

/** Drops empty filters so they don't travel as "accountId=". */
function clean(params: object): Record<string, unknown> {
  return Object.fromEntries(Object.entries(params).filter(([, v]) => v !== null && v !== undefined && v !== ''))
}

export const accountsApi = {
  list: (includeArchived = false) => api.get<Account[]>('/accounts', { params: { includeArchived } }).then((r) => r.data),
  get: (id: number) => api.get<AccountDetail>(`/accounts/${id}`).then((r) => r.data),
  ledger: (id: number, page: number, pageSize: number, range?: { from: string; to: string }) =>
    api.get<LedgerPage>(`/accounts/${id}/ledger`, { params: { page, pageSize, ...range } }).then((r) => r.data),
  balance: (id: number, asOf: string) => api.get<{ balance: number }>(`/accounts/${id}/balance`, { params: { asOf } }).then((r) => r.data.balance),
  netWorth: (scope: ReportScope, asOf?: string) => api.get<NetWorth>('/accounts/net-worth', { params: { scope, asOf } }).then((r) => r.data),
  create: (body: SaveAccount) => api.post<Account>('/accounts', body).then((r) => r.data),
  update: (id: number, body: SaveAccount) => api.put<Account>(`/accounts/${id}`, body).then((r) => r.data),
  archive: (id: number, adjustToZero: boolean) => api.post<Account>(`/accounts/${id}/archive`, { adjustToZero }).then((r) => r.data),
  unarchive: (id: number) => api.post<Account>(`/accounts/${id}/unarchive`).then((r) => r.data),
  remove: (id: number) => api.delete(`/accounts/${id}`),
}

export const categoriesApi = {
  list: () => api.get<Category[]>('/categories').then((r) => r.data),
  create: (body: { name: string; kind: CategoryKind; parentId: number | null; color: string | null; icon: string | null }) => api.post<Category>('/categories', body).then((r) => r.data),
  update: (id: number, body: { name: string; parentId: number | null; color: string | null; icon: string | null }) => api.put<Category>(`/categories/${id}`, body).then((r) => r.data),
  move: (id: number, direction: 'up' | 'down') => api.post(`/categories/${id}/move-${direction}`),
  archive: (id: number) => api.post(`/categories/${id}/archive`),
  unarchive: (id: number) => api.post(`/categories/${id}/unarchive`),
  merge: (id: number, targetId: number) => api.post(`/categories/${id}/merge-into/${targetId}`),
}

export const reportsApi = {
  get: (filter: { from: string; to: string; scope: ReportScope; netWorthOnly?: boolean }) =>
    api.get<Report>('/reports', { params: filter }).then((r) => r.data),
  netWorth: (dates: string[], scope: ReportScope) =>
    api.get<{ date: string; total: number }[]>('/reports/net-worth', { params: { date: dates, scope }, paramsSerializer: { indexes: null } }).then((r) => r.data),
}

export const budgetsApi = {
  /** `date` is any day of the budget month wanted. */
  get: (date: string, scope: BudgetScope) => api.get<Budget>(`/budgets/${date}`, { params: { scope } }).then((r) => r.data),
  save: (date: string, scope: BudgetScope, body: SaveBudget) => api.put<Budget>(`/budgets/${date}`, body, { params: { scope } }).then((r) => r.data),
  copy: (date: string, scope: BudgetScope) => api.post<Budget>(`/budgets/${date}/copy-from-previous`, null, { params: { scope } }).then((r) => r.data),
}

export const tagsApi = {
  list: () => api.get<string[]>('/tags').then((r) => r.data),
  rename: (name: string, newName: string) => api.put('/tags', { name, newName }),
  remove: (name: string) => api.delete('/tags', { params: { name } }),
}

export const entriesApi = {
  list: (filter: EntryFilter) => api.get<EntryList>('/transactions', { params: clean(filter) }).then((r) => r.data),
  payees: (q: string) => api.get<PayeeSuggestion[]>('/transactions/payees', { params: clean({ q }) }).then((r) => r.data),
  create: (body: SaveEntry) => api.post<Entry>('/transactions', body).then((r) => r.data),
  update: (id: number, body: SaveEntry) => api.put<Entry>(`/transactions/${id}`, body).then((r) => r.data),
  remove: (id: number) => api.delete(`/transactions/${id}`),
  restore: (id: number) => api.post<Entry>(`/transactions/${id}/restore`).then((r) => r.data),
}
