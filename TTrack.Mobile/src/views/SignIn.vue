<script setup lang="ts">
import { ref } from 'vue'
import { Capacitor } from '@capacitor/core'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Password from 'primevue/password'
import { login, serverUrl, setServerUrl } from '@/api/client'
import { signInErrorText } from '@/api/errors'

const native = Capacitor.isNativePlatform()
const server = ref(serverUrl())
const email = ref('')
const password = ref('')
const error = ref('')
const busy = ref(false)

async function submit() {
  error.value = ''
  // The password and every balance travel to this address: on a phone, encrypted only.
  if (native && !server.value.trim().startsWith('https://')) {
    error.value = 'Enter the T-Track address, starting with https://'
    return
  }
  busy.value = true
  try {
    setServerUrl(server.value)
    await login(email.value, password.value)
  } catch (e) {
    error.value = signInErrorText(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form class="stack" novalidate @submit.prevent="submit">
    <h1>T-Track</h1>
    <Message v-if="error" severity="error">{{ error }}</Message>
    <label for="server">T-Track address</label>
    <InputText id="server" v-model="server" type="url" inputmode="url" autocapitalize="off" :placeholder="native ? 'https://pc-name.tailnet.ts.net' : 'blank for local dev'" />
    <label for="email">Email</label>
    <InputText id="email" v-model="email" type="email" autocomplete="username" autocapitalize="off" />
    <label for="password">Password</label>
    <Password v-model="password" input-id="password" :feedback="false" toggle-mask fluid :input-props="{ autocomplete: 'current-password' }" />
    <Button type="submit" label="Sign in" :loading="busy" :disabled="busy" />
    <small class="muted">New to T-Track? Register on the web app first.</small>
  </form>
</template>
