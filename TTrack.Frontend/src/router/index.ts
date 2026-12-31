import { createRouter, createWebHistory } from 'vue-router'
import { onIdentityChange, onSessionChange } from '@/api/client'
import { useAuthStore } from '@/stores/auth'
import { usePreferencesStore } from '@/stores/preferences'
// Not loaded on demand like the others: signing out must get off the screen even when the server can't be reached.
import LoginView from '@/views/LoginView.vue'

declare module 'vue-router' {
  interface RouteMeta {
    /** Reachable without signing in (sign-in / register). */
    public?: boolean
    title?: string
  }
}

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/login', name: 'login', component: LoginView, meta: { public: true, title: 'Sign in' } },
    { path: '/register', name: 'register', component: () => import('@/views/RegisterView.vue'), meta: { public: true, title: 'Create account' } },
    {
      path: '/',
      component: () => import('@/components/AppLayout.vue'),
      children: [
        { path: '', name: 'dashboard', component: () => import('@/views/DashboardView.vue'), meta: { title: 'Dashboard' } },
        { path: 'transactions', name: 'transactions', component: () => import('@/views/TransactionsView.vue'), meta: { title: 'Transactions' } },
        { path: 'reports', name: 'reports', component: () => import('@/views/ReportsView.vue'), meta: { title: 'Reports' } },
        { path: 'budgets', name: 'budgets', component: () => import('@/views/BudgetsView.vue'), meta: { title: 'Budgets' } },
        { path: 'accounts', name: 'accounts', component: () => import('@/views/AccountsView.vue'), meta: { title: 'Accounts' } },
        { path: 'accounts/:id(\\d+)', name: 'account', component: () => import('@/views/AccountView.vue'), meta: { title: 'Account' } },
        { path: 'settings/:tab?', name: 'settings', component: () => import('@/views/SettingsView.vue'), meta: { title: 'Settings' } },
      ],
    },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

router.beforeEach(async (to) => {
  const auth = useAuthStore()
  await auth.init()

  if (!to.meta.public && !auth.isAuthenticated) {
    return { name: 'login', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }
  }
  if (to.meta.public && auth.isAuthenticated) return { name: 'dashboard' }

  const prefs = usePreferencesStore()
  if (auth.isAuthenticated && !prefs.loaded) {
    await prefs.load().catch(() => undefined) // preferences are a convenience; never block navigation on them
  }
  return true
})

router.afterEach((to) => {
  document.title = to.meta.title ? `${to.meta.title} · T-Track` : 'T-Track'
})

// Someone else signed in from another tab of this browser: start over as them, with nothing of the first person left.
onIdentityChange(() => window.location.assign('/'))

// When the session ends while someone is on a signed-in screen (refresh token expired, member deactivated, signed out
// in another tab), go to sign-in at once instead of leaving a page where every action fails. Coming back after
// signing in returns to the same screen.
onSessionChange((auth) => {
  if (auth) return
  usePreferencesStore().reset()
  const current = router.currentRoute.value
  if (current.matched.length === 0 || current.meta.public) return // first load, or already on sign-in/register
  void router.replace({ name: 'login', query: { redirect: current.fullPath } })
})
