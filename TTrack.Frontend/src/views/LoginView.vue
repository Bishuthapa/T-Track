<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import AuthCard from '@/components/AuthCard.vue'
import { useAuthStore } from '@/stores/auth'
import { useForm } from '@/composables/useForm'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()
const { errors, message, saving, clear, submit } = useForm()

const email = ref('')
const password = ref('')

async function onSubmit() {
  // Client-side required checks first, in the same error object the server uses.
  clear()
  if (!email.value.trim()) errors.email = 'Email is required.'
  if (!password.value) errors.password = 'Password is required.'
  if (Object.keys(errors).length) return

  if (await submit(() => auth.login(email.value.trim(), password.value))) {
    const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/') ? route.query.redirect : '/'
    await router.replace(redirect)
  }
}
</script>

<template>
  <AuthCard title="Sign in" subtitle="Your family's money, in one place.">
    <form novalidate @submit.prevent="onSubmit">
      <Message v-if="message" severity="error" class="mb">{{ message }}</Message>
      <Message v-else-if="auth.signOutUnconfirmed" severity="warn" class="mb">
        You are signed out on this screen, but T-Track couldn't be reached. Open it here again later to finish signing out.
      </Message>

      <div class="field">
        <label for="email">Email</label>
        <InputText id="email" v-model="email" type="email" autocomplete="username" :invalid="!!errors.email" autofocus @input="clear('email')" />
        <small v-if="errors.email" class="field-error">{{ errors.email }}</small>
      </div>

      <div class="field">
        <label for="password">Password</label>
        <Password
          v-model="password"
          input-id="password"
          :feedback="false"
          toggle-mask
          fluid
          autocomplete="current-password"
          :invalid="!!errors.password"
          @input="clear('password')"
        />
        <small v-if="errors.password" class="field-error">{{ errors.password }}</small>
      </div>

      <Button type="submit" label="Sign in" class="full-width" :loading="saving" :disabled="saving" />
    </form>

    <p class="switch">
      New here? <RouterLink to="/register">Create an account</RouterLink>
    </p>
  </AuthCard>
</template>

<style scoped>
.mb {
  margin-bottom: 1rem;
}

.switch {
  margin: 1.25rem 0 0;
  text-align: center;
  font-size: 0.9rem;
}
</style>
