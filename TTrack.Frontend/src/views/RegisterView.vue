<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import ProgressSpinner from 'primevue/progressspinner'
import AuthCard from '@/components/AuthCard.vue'
import { authApi } from '@/api/auth'
import type { RegistrationStatus } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useForm } from '@/composables/useForm'
import { parseError } from '@/utils/problem'

const auth = useAuthStore()
const router = useRouter()
const { errors, message, saving, clear, submit } = useForm()

const status = ref<RegistrationStatus | null>(null)
const loadError = ref('')
const form = ref({ displayName: '', email: '', password: '', inviteCode: '', householdName: '' })

/** AUTH-AND-SETTINGS D3: the first person creates the household; after that you need an invite code. */
const createsHousehold = computed(() => status.value && (!status.value.householdExists || status.value.openRegistration) && !form.value.inviteCode.trim())
const needsInvite = computed(() => status.value?.householdExists && !status.value.openRegistration)

onMounted(async () => {
  try {
    status.value = await authApi.registrationStatus()
  } catch (e) {
    loadError.value = parseError(e).message
  }
})

async function onSubmit() {
  clear()
  const f = form.value
  if (!f.displayName.trim()) errors.displayName = 'Name is required.'
  if (!f.email.trim()) errors.email = 'Email is required.'
  if (f.password.length < 8) errors.password = 'Password must be at least 8 characters.'
  if (needsInvite.value && !f.inviteCode.trim()) errors.inviteCode = 'Ask your household owner for an invite code.'
  if (Object.keys(errors).length) return

  const ok = await submit(() =>
    auth.register({
      displayName: f.displayName.trim(),
      email: f.email.trim(),
      password: f.password,
      inviteCode: f.inviteCode.trim() || null,
      householdName: createsHousehold.value ? f.householdName.trim() || null : null,
    }),
  )
  if (ok) await router.replace('/')
}
</script>

<template>
  <AuthCard
    title="Create your account"
    :subtitle="!status ? '' : createsHousehold ? 'You are setting up a new household. You will be its owner.' : 'Join your family\'s household with the invite code they gave you.'"
  >
    <div v-if="!status && !loadError" class="loading"><ProgressSpinner style="width: 2rem; height: 2rem" /></div>
    <Message v-else-if="loadError" severity="error">{{ loadError }}</Message>

    <form v-else novalidate @submit.prevent="onSubmit">
      <Message v-if="message" severity="error" class="mb">{{ message }}</Message>

      <div class="field">
        <label for="displayName">Your name</label>
        <InputText id="displayName" v-model="form.displayName" autocomplete="name" :invalid="!!errors.displayName" autofocus @input="clear('displayName')" />
        <small v-if="errors.displayName" class="field-error">{{ errors.displayName }}</small>
      </div>

      <div class="field">
        <label for="email">Email</label>
        <InputText id="email" v-model="form.email" type="email" autocomplete="username" :invalid="!!errors.email" @input="clear('email')" />
        <small v-if="errors.email" class="field-error">{{ errors.email }}</small>
      </div>

      <div class="field">
        <label for="password">Password</label>
        <Password v-model="form.password" input-id="password" toggle-mask fluid autocomplete="new-password" :invalid="!!errors.password" @input="clear('password')" />
        <small v-if="errors.password" class="field-error">{{ errors.password }}</small>
        <small v-else class="field-hint">At least 8 characters. A short sentence is easy to remember.</small>
      </div>

      <div v-if="status?.householdExists" class="field">
        <label for="inviteCode">Invite code<span v-if="!needsInvite"> (optional)</span></label>
        <InputText id="inviteCode" v-model="form.inviteCode" placeholder="ABCD-2345" autocomplete="off" :invalid="!!errors.inviteCode" @input="clear('inviteCode')" />
        <small v-if="errors.inviteCode" class="field-error">{{ errors.inviteCode }}</small>
      </div>

      <div v-if="createsHousehold" class="field">
        <label for="householdName">Household name (optional)</label>
        <InputText id="householdName" v-model="form.householdName" placeholder="Thapa family" :invalid="!!errors.householdName" @input="clear('householdName')" />
        <small v-if="errors.householdName" class="field-error">{{ errors.householdName }}</small>
      </div>

      <Button type="submit" label="Create account" class="full-width" :loading="saving" :disabled="saving" />
    </form>

    <p class="switch">Already have an account? <RouterLink to="/login">Sign in</RouterLink></p>
  </AuthCard>
</template>

<style scoped>
.loading {
  display: grid;
  place-items: center;
  padding: 2rem;
}

.mb {
  margin-bottom: 1rem;
}

.switch {
  margin: 1.25rem 0 0;
  text-align: center;
  font-size: 0.9rem;
}
</style>
