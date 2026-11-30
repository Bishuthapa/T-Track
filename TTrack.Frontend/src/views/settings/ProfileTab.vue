<script setup lang="ts">
import { ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { authApi } from '@/api/auth'
import { useAuthStore } from '@/stores/auth'
import { useForm } from '@/composables/useForm'

const auth = useAuthStore()
const toast = useToast()
const { errors, message, saving, clear, submit } = useForm()
const displayName = ref(auth.user?.displayName ?? '')

async function save() {
  clear()
  if (!displayName.value.trim()) {
    errors.displayName = 'Name is required.'
    return
  }
  const ok = await submit(async () => {
    const me = await authApi.updateProfile(displayName.value.trim())
    auth.patchUser({ displayName: me.displayName })
  })
  if (ok) toast.add({ severity: 'success', summary: 'Profile saved', life: 2500 })
}
</script>

<template>
  <form class="panel" novalidate @submit.prevent="save">
    <Message v-if="message" severity="error" class="mb">{{ message }}</Message>
    <div class="field">
      <label for="displayName">Name</label>
      <InputText id="displayName" v-model="displayName" :invalid="!!errors.displayName" @input="clear('displayName')" />
      <small v-if="errors.displayName" class="field-error">{{ errors.displayName }}</small>
      <small v-else class="field-hint">Shown to your family as "added by" on shared transactions.</small>
    </div>
    <div class="field">
      <label for="email">Email</label>
      <InputText id="email" :model-value="auth.user?.email" disabled />
    </div>
    <Button type="submit" label="Save" :loading="saving" :disabled="saving" />
  </form>
</template>

<style scoped>
.panel {
  max-width: 28rem;
  padding-top: 0.5rem;
}

.mb {
  margin-bottom: 1rem;
}
</style>
