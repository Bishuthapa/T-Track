<script setup lang="ts">
import { ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Password from 'primevue/password'
import Message from 'primevue/message'
import { authApi } from '@/api/auth'
import { useForm } from '@/composables/useForm'

const toast = useToast()
const { errors, message, saving, clear, submit } = useForm()
const form = ref({ currentPassword: '', newPassword: '', confirm: '' })

async function save() {
  clear()
  const f = form.value
  if (!f.currentPassword) errors.currentPassword = 'Current password is required.'
  if (f.newPassword.length < 8) errors.newPassword = 'Password must be at least 8 characters.'
  else if (f.newPassword === f.currentPassword) errors.newPassword = 'New password must be different from the current one.'
  if (f.confirm !== f.newPassword) errors.confirm = 'The two new passwords do not match.'
  if (Object.keys(errors).length) return

  if (await submit(() => authApi.changePassword(f.currentPassword, f.newPassword))) {
    form.value = { currentPassword: '', newPassword: '', confirm: '' }
    toast.add({ severity: 'success', summary: 'Password changed', detail: 'Your other devices have been signed out.', life: 4000 })
  }
}
</script>

<template>
  <form class="panel" novalidate @submit.prevent="save">
    <h3>Change password</h3>
    <Message v-if="message" severity="error" class="mb">{{ message }}</Message>

    <div class="field">
      <label for="currentPassword">Current password</label>
      <Password v-model="form.currentPassword" input-id="currentPassword" :feedback="false" toggle-mask fluid autocomplete="current-password" :invalid="!!errors.currentPassword" @input="clear('currentPassword')" />
      <small v-if="errors.currentPassword" class="field-error">{{ errors.currentPassword }}</small>
    </div>
    <div class="field">
      <label for="newPassword">New password</label>
      <Password v-model="form.newPassword" input-id="newPassword" toggle-mask fluid autocomplete="new-password" :invalid="!!errors.newPassword" @input="clear('newPassword')" />
      <small v-if="errors.newPassword" class="field-error">{{ errors.newPassword }}</small>
    </div>
    <div class="field">
      <label for="confirm">Repeat new password</label>
      <Password v-model="form.confirm" input-id="confirm" :feedback="false" toggle-mask fluid autocomplete="new-password" :invalid="!!errors.confirm" @input="clear('confirm')" />
      <small v-if="errors.confirm" class="field-error">{{ errors.confirm }}</small>
    </div>

    <Button type="submit" label="Change password" :loading="saving" :disabled="saving" />
    <p class="field-hint note">Changing your password signs you out on every other phone and computer.</p>
  </form>
</template>

<style scoped>
.panel {
  max-width: 28rem;
  padding-top: 0.5rem;
}

h3 {
  margin: 0 0 1rem;
}

.mb {
  margin-bottom: 1rem;
}

.note {
  margin-top: 1rem;
}
</style>
