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
