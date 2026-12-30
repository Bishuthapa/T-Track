<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { App as Phone } from '@capacitor/app'
import { Capacitor } from '@capacitor/core'
import Button from 'primevue/button'
import { logout } from '@/api/client'
import { useSession } from '@/stores/session'
import { useMoney } from '@/stores/money'
import SignIn from '@/views/SignIn.vue'
import Home from '@/views/Home.vue'
import QuickAdd from '@/views/QuickAdd.vue'

const session = useSession()
const money = useMoney()
const adding = ref(false)

watch(
  () => session.user?.userId,
  (id) => {
    money.clear()
    adding.value = false
    if (id) void money.load()
  },
)

/** The way out when the address of the home PC changed: Retry would never succeed. */
const leaving = ref(false)

async function signInAgain() {
  leaving.value = true
  try {
    await logout()
    await session.start()
  } finally {
    leaving.value = false
  }
}

onMounted(() => {
  void session.start()
  if (!Capacitor.isNativePlatform()) return
  // Back closes quick-add first; from the home screen it leaves the app.
  void Phone.addListener('backButton', () => {
    if (!adding.value) void Phone.exitApp()
    else if (!money.saving) adding.value = false
  })
  void Phone.addListener('resume', () => {
    if (session.user) void money.load()
  })
})
</script>

<template>
  <p v-if="session.state === 'starting'" class="muted">Opening T-Track…</p>
  <div v-else-if="session.state === 'offline'" class="stack">
    <p>{{ session.error }}</p>
    <Button label="Retry" @click="session.start()" />
    <Button label="Sign in again" text :loading="leaving" :disabled="leaving" @click="signInAgain()" />
  </div>
  <SignIn v-else-if="!session.user" />
  <QuickAdd v-else-if="adding" @close="adding = false" />
  <Home v-else @add="adding = true" />
</template>
