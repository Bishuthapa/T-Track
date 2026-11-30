import { api } from './client'
import type { AuthResponse, Me, RegisterRequest, RegistrationStatus } from './types'

const noRefresh = { skipAuthRefresh: true }

export const authApi = {
  registrationStatus: () => api.get<RegistrationStatus>('/auth/registration-status', noRefresh).then((r) => r.data),
  register: (body: RegisterRequest) => api.post<AuthResponse>('/auth/register', body, noRefresh).then((r) => r.data),
  login: (email: string, password: string) =>
    api.post<AuthResponse>('/auth/login', { email, password }, noRefresh).then((r) => r.data),
  logout: () => api.post('/auth/logout', null, noRefresh),
  changePassword: (currentPassword: string, newPassword: string) =>
    api.post('/auth/change-password', { currentPassword, newPassword }),
  me: () => api.get<Me>('/me').then((r) => r.data),
  updateProfile: (displayName: string) => api.put<Me>('/me', { displayName }).then((r) => r.data),
}
