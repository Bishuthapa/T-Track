import { api } from './client'
import type { CreatedInvite, Household, HouseholdSettings, Invite, Member, MemberRole, UserSettings } from './types'

export const householdApi = {
  get: () => api.get<Household>('/household').then((r) => r.data),
  rename: (name: string) => api.put<Household>('/household', { name }).then((r) => r.data),
  settings: () => api.get<HouseholdSettings>('/household/settings').then((r) => r.data),
  updateSettings: (body: HouseholdSettings) => api.put<HouseholdSettings>('/household/settings', body).then((r) => r.data),
  invites: () => api.get<Invite[]>('/household/invites').then((r) => r.data),
  createInvite: () => api.post<CreatedInvite>('/household/invites').then((r) => r.data),
  cancelInvite: (id: number) => api.delete(`/household/invites/${id}`),
  updateMember: (userId: string, body: { displayName?: string; role?: MemberRole; isActive?: boolean }) =>
    api.put<Member>(`/household/members/${encodeURIComponent(userId)}`, body).then((r) => r.data),
}

export const meApi = {
  settings: () => api.get<UserSettings>('/me/settings').then((r) => r.data),
  updateSettings: (body: UserSettings) => api.put<UserSettings>('/me/settings', body).then((r) => r.data),
}
