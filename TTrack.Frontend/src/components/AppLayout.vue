<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Drawer from 'primevue/drawer'
import Menu from 'primevue/menu'
import Tag from 'primevue/tag'
import EntryDialog from './EntryDialog.vue'
import { useAuthStore } from '@/stores/auth'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'

const auth = useAuthStore()
const prefs = usePreferencesStore()
const money = useMoneyStore()
const router = useRouter()
const route = useRoute()

const drawerOpen = ref(false)
const userMenu = ref<InstanceType<typeof Menu>>()
const signingOut = ref(false)

/** Live screens, then what's coming (BUILD-PLAN phases) so the family can see the roadmap. */
const nav = [
  { label: 'Dashboard', icon: 'pi pi-home', to: { name: 'dashboard' } },
  { label: 'Transactions', icon: 'pi pi-list', to: { name: 'transactions' } },
  { label: 'Accounts', icon: 'pi pi-wallet', to: { name: 'accounts' } },
  { label: 'Reports', icon: 'pi pi-chart-pie', to: { name: 'reports' } },
  { label: 'Budgets', icon: 'pi pi-percentage', to: { name: 'budgets' } },
  { label: 'Settings', icon: 'pi pi-cog', to: { name: 'settings' } },
]
const soon = [
  { label: 'Recurring', icon: 'pi pi-sync', phase: 4 },
  { label: 'Loans & Goals', icon: 'pi pi-flag', phase: 5 },
]

const isDark = computed(() => prefs.isDark) // reactive, follows the OS when the theme is "System"

async function toggleTheme() {
  const theme = isDark.value ? 'Light' : 'Dark'
  prefs.settings = { ...prefs.settings, theme } // apply at once…
  await prefs.save({ ...prefs.settings, theme }).catch(() => undefined) // …and remember it
}

const userItems = computed(() => [
  { label: auth.user?.email ?? '', disabled: true },
  { separator: true },
  { label: 'Settings', icon: 'pi pi-cog', command: () => router.push({ name: 'settings' }) },
  { label: 'Sign out', icon: 'pi pi-sign-out', command: signOut },
])

async function signOut() {
  signingOut.value = true
  try {
    await auth.logout()
  } finally {
    prefs.reset()
    signingOut.value = false
    await router.push({ name: 'login' })
  }
}

function isActive(name: string) {
  return route.name === name || (name === 'accounts' && route.name === 'account')
}

/** N anywhere adds an entry — but never while typing, or with another dialog open. */
function onKey(event: KeyboardEvent) {
  if (event.key.toLowerCase() !== 'n' || event.ctrlKey || event.metaKey || event.altKey || event.defaultPrevented) return
  const target = event.target
  if (target instanceof Element && target.closest('input, textarea, select, [contenteditable], [role="combobox"], [role="listbox"], [role="dialog"]')) return
  if (document.querySelector('[role="dialog"], [role="alertdialog"]')) return
  event.preventDefault()
  money.openNew()
}
onMounted(() => {
  window.addEventListener('keydown', onKey)
  document.addEventListener('visibilitychange', onVisible)
})
onUnmounted(() => {
  window.removeEventListener('keydown', onKey)
  document.removeEventListener('visibilitychange', onVisible)
})

// Accounts and categories are shared: fetch them again on each page and on coming back to the app.
// On failure the dashboard and the entry form show money.loadError with a Retry.
watch(() => route.name, () => void money.load(), { immediate: true })
function onVisible() {
  if (document.visibilityState === 'visible') void money.load()
}
</script>

<template>
  <div class="shell">
    <aside class="sidebar">
      <RouterLink to="/" class="brand">
        <span class="logo">T</span>
        <span>T-Track</span>
      </RouterLink>
      <nav>
        <RouterLink
          v-for="item in nav"
          :key="item.label"
          :to="item.to"
          class="nav-item"
          :class="{ active: isActive(item.to.name) }"
        >
          <i :class="item.icon" /> {{ item.label }}
        </RouterLink>
        <div class="nav-section">Coming next</div>
        <span v-for="item in soon" :key="item.label" class="nav-item disabled" :title="`Arrives in phase ${item.phase}`">
          <i :class="item.icon" /> {{ item.label }}
          <Tag :value="`P${item.phase}`" severity="secondary" class="phase-tag" />
        </span>
      </nav>
    </aside>

    <Drawer v-model:visible="drawerOpen" header="T-Track" class="mobile-drawer">
      <nav>
        <RouterLink v-for="item in nav" :key="item.label" :to="item.to" class="nav-item" @click="drawerOpen = false">
          <i :class="item.icon" /> {{ item.label }}
        </RouterLink>
      </nav>
    </Drawer>

    <div class="main">
      <header class="topbar">
        <Button icon="pi pi-bars" text rounded class="menu-button" aria-label="Open menu" @click="drawerOpen = true" />
        <div class="household">
          <i class="pi pi-users" />
          <span>{{ auth.user?.householdName }}</span>
        </div>
        <div class="actions">
          <Button icon="pi pi-plus" rounded size="small" aria-label="Add entry" title="Add entry (N)" class="add" @click="money.openNew()" />
          <Button
            :icon="isDark ? 'pi pi-sun' : 'pi pi-moon'"
            text
            rounded
            :aria-label="isDark ? 'Switch to light mode' : 'Switch to dark mode'"
            @click="toggleTheme"
          />
          <Button
            :label="auth.user?.displayName"
            icon="pi pi-user"
            text
            :loading="signingOut"
            aria-haspopup="true"
            @click="userMenu?.toggle($event)"
          />
          <Menu ref="userMenu" :model="userItems" popup />
        </div>
      </header>
      <main class="content">
        <RouterView />
      </main>
    </div>
    <EntryDialog />
  </div>
</template>

<style scoped>
.shell {
  display: flex;
  min-height: 100vh;
}

.sidebar {
  width: var(--tt-sidebar-width);
  flex-shrink: 0;
  background: var(--p-content-background);
  border-right: 1px solid var(--p-content-border-color);
  padding: 1rem 0.75rem;
  position: sticky;
  top: 0;
  height: 100vh;
  overflow-y: auto;
}

.brand {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  font-weight: 700;
  font-size: 1.125rem;
  color: var(--p-text-color);
  text-decoration: none;
  padding: 0.25rem 0.5rem 1.25rem;
}

.logo {
  display: grid;
  place-items: center;
  width: 2rem;
  height: 2rem;
  border-radius: 8px;
  background: var(--p-primary-color);
  color: var(--p-primary-contrast-color);
}

.nav-item {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  color: var(--p-text-color);
  text-decoration: none;
  font-weight: 500;
}

.nav-item:hover:not(.disabled) {
  background: var(--p-content-hover-background);
}

.nav-item.active {
  background: var(--p-highlight-background);
  color: var(--p-highlight-color);
}

.nav-item.disabled {
  color: var(--p-text-muted-color);
  cursor: default;
}

.phase-tag {
  margin-left: auto;
  font-size: 0.6875rem;
}

.nav-section {
  margin: 1.25rem 0.75rem 0.5rem;
  font-size: 0.75rem;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  color: var(--p-text-muted-color);
}

.main {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
}

.topbar {
  height: var(--tt-topbar-height);
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0 var(--tt-gutter);
  background: var(--p-content-background);
  border-bottom: 1px solid var(--p-content-border-color);
  position: sticky;
  top: 0;
  z-index: 5;
}

.household {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-weight: 600;
  min-width: 0;
}

.household span {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.actions {
  margin-left: auto;
  display: flex;
  align-items: center;
}

.content {
  padding: 1.5rem var(--tt-gutter);
  max-width: 72rem;
  width: 100%;
  margin: 0 auto;
}

.menu-button {
  display: none;
}

.add {
  margin-right: 0.25rem;
}

@media (max-width: 767px) {
  .sidebar {
    display: none;
  }

  .menu-button {
    display: inline-flex;
  }

  .actions :deep(.p-button-label) {
    display: none;
  }
}
</style>
