<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Card from 'primevue/card'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'
import DualDate from '@/components/DualDate.vue'
import { householdApi } from '@/api/household'
import type { CreatedInvite, Household, HouseholdSettings, Invite, Member } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useForm } from '@/composables/useForm'
import { parseError } from '@/utils/problem'

const auth = useAuthStore()
const toast = useToast()
const confirm = useConfirm()

const household = ref<Household | null>(null)
const settings = ref<HouseholdSettings | null>(null)
const invites = ref<Invite[]>([])
const loadError = ref('')

const nameForm = useForm()
const householdName = ref('')
const settingsForm = useForm()

const inviting = ref(false)
const newInvite = ref<CreatedInvite | null>(null)
const busyRow = ref<string | number | null>(null) // per-row spinner (CONVENTIONS Rule 9)

const monthModes = [
  { label: 'AD calendar month', value: 'AdMonth' },
  { label: 'BS month (Baisakh, Jestha, …)', value: 'BsMonth' },
  { label: 'From a day of the month (e.g. salary day)', value: 'FromDay' },
]

async function load() {
  loadError.value = ''
  try {
    const [h, s] = await Promise.all([householdApi.get(), householdApi.settings()])
    household.value = h
    householdName.value = h.name
    settings.value = s
    if (auth.isOwner) invites.value = await householdApi.invites()
  } catch (e) {
    loadError.value = parseError(e).message
  }
}
onMounted(load)

async function rename() {
  nameForm.clear()
  if (!householdName.value.trim()) {
    nameForm.errors.name = 'Household name is required.'
    return
  }
  const ok = await nameForm.submit(async () => {
    household.value = await householdApi.rename(householdName.value.trim())
    auth.patchUser({ householdName: household.value.name })
  })
  if (ok) toast.add({ severity: 'success', summary: 'Household renamed', life: 2500 })
}

async function saveSettings() {
  if (!settings.value) return
  const body = { ...settings.value }
  if (body.budgetMonthMode !== 'FromDay') body.budgetMonthStartDay = null
  const ok = await settingsForm.submit(async () => (settings.value = await householdApi.updateSettings(body)))
  if (ok) toast.add({ severity: 'success', summary: 'Household settings saved', life: 2500 })
}

async function createInvite() {
  inviting.value = true
  try {
    newInvite.value = await householdApi.createInvite()
    invites.value = await householdApi.invites()
  } catch (e) {
    toast.add({ severity: 'error', summary: 'Could not create invite', detail: parseError(e).message, life: 4000 })
  } finally {
    inviting.value = false
  }
}

async function copyCode() {
  if (!newInvite.value) return
  try {
    // navigator.clipboard is missing on plain-http addresses other than localhost.
    if (!navigator.clipboard) throw new Error('Clipboard not available')
    await navigator.clipboard.writeText(newInvite.value.code)
    toast.add({ severity: 'info', summary: 'Code copied', life: 1500 })
  } catch {
    toast.add({ severity: 'warn', summary: 'Could not copy', detail: 'Write the code down or select it by hand.', life: 4000 })
  }
}

function cancelInvite(invite: Invite) {
  confirm.require({
    header: 'Cancel invite?',
    message: 'The code will stop working.',
    acceptLabel: 'Cancel invite',
    rejectLabel: 'Keep',
    acceptProps: { severity: 'danger' },
    accept: async () => {
      busyRow.value = invite.id
      try {
        await householdApi.cancelInvite(invite.id)
        invites.value = invites.value.filter((i) => i.id !== invite.id)
      } catch (e) {
        toast.add({ severity: 'error', summary: 'Could not cancel', detail: parseError(e).message, life: 4000 })
      } finally {
        busyRow.value = null
      }
    },
  })
}

async function updateMember(member: Member, patch: { role?: Member['role']; isActive?: boolean }, done: string) {
  busyRow.value = member.userId
  try {
    const updated = await householdApi.updateMember(member.userId, patch)
    Object.assign(member, updated)
    toast.add({ severity: 'success', summary: done, life: 2500 })
    if (member.userId === auth.user?.userId && updated.role !== auth.user.role) {
      auth.patchUser({ role: updated.role })
    }
  } catch (e) {
    toast.add({ severity: 'error', summary: 'Not changed', detail: parseError(e).message, life: 5000 })
  } finally {
    busyRow.value = null
  }
}

function toggleActive(member: Member) {
  if (!member.isActive) return updateMember(member, { isActive: true }, `${member.displayName} can sign in again`)
  confirm.require({
    header: `Deactivate ${member.displayName}?`,
    message: 'They are signed out everywhere and cannot sign in. Their private accounts stay hidden — nobody, including you, can open them.',
    acceptLabel: 'Deactivate',
    rejectLabel: 'Keep',
    acceptProps: { severity: 'danger' },
    accept: () => updateMember(member, { isActive: false }, `${member.displayName} deactivated`),
  })
}
</script>

<template>
  <div class="household-tab">
    <Message v-if="loadError" severity="error">
      {{ loadError }} <Button label="Retry" text size="small" @click="load" />
    </Message>

    <template v-if="household && settings">
      <!-- Name -->
      <Card>
        <template #title>Household name</template>
        <template #content>
          <form v-if="auth.isOwner" class="inline-form" novalidate @submit.prevent="rename">
            <div class="field grow">
              <InputText v-model="householdName" aria-label="Household name" :invalid="!!nameForm.errors.name" @input="nameForm.clear('name')" />
              <small v-if="nameForm.errors.name" class="field-error">{{ nameForm.errors.name }}</small>
            </div>
            <Button type="submit" label="Rename" outlined :loading="nameForm.saving.value" :disabled="nameForm.saving.value" />
          </form>
          <p v-else class="value">{{ household.name }}</p>
        </template>
      </Card>

      <!-- Members -->
      <Card>
        <template #title>
          <div class="card-title">
            <span>Members</span>
            <Button v-if="auth.isOwner" label="Invite someone" icon="pi pi-user-plus" size="small" :loading="inviting" :disabled="inviting" @click="createInvite" />
          </div>
        </template>
        <template #content>
          <DataTable :value="household.members" data-key="userId" size="small">
            <Column field="displayName" header="Name">
              <template #body="{ data }">
                <strong>{{ data.displayName }}</strong>
                <span v-if="data.userId === auth.user?.userId" class="muted"> (you)</span>
                <div class="muted small">{{ data.email }}</div>
              </template>
            </Column>
            <Column header="Role">
              <template #body="{ data }">
                <Tag :value="data.role" :severity="data.role === 'Owner' ? 'info' : 'secondary'" />
                <Tag v-if="!data.isActive" value="Deactivated" severity="danger" class="ml" />
              </template>
            </Column>
            <Column header="Joined">
              <template #body="{ data }"><DualDate :date="data.joinedAt" /></template>
            </Column>
            <Column v-if="auth.isOwner" header="" class="actions-col">
              <template #body="{ data }">
                <div class="row-actions">
                  <Button
                    :label="data.role === 'Owner' ? 'Make member' : 'Make owner'"
                    text
                    size="small"
                    :disabled="busyRow !== null || !data.isActive"
                    @click="updateMember(data, { role: data.role === 'Owner' ? 'Member' : 'Owner' }, 'Role changed')"
                  />
                  <Button
                    :label="data.isActive ? 'Deactivate' : 'Reactivate'"
                    :severity="data.isActive ? 'danger' : 'secondary'"
                    text
                    size="small"
                    :loading="busyRow === data.userId"
                    :disabled="busyRow !== null || data.userId === auth.user?.userId"
                    @click="toggleActive(data)"
                  />
                </div>
              </template>
            </Column>
          </DataTable>

          <div v-if="auth.isOwner && invites.length" class="invites">
            <h4>Open invites</h4>
            <div v-for="invite in invites" :key="invite.id" class="invite-row">
              <span>Created <DualDate :date="invite.createdAt" display="AD" inline /> · expires {{ new Date(invite.expiresAt).toLocaleString() }}</span>
              <Button label="Cancel" text severity="danger" size="small" :loading="busyRow === invite.id" :disabled="busyRow !== null" @click="cancelInvite(invite)" />
            </div>
          </div>
        </template>
      </Card>

      <!-- Household settings -->
      <Card>
        <template #title>Money settings</template>
        <template #subtitle>Shared by the whole household{{ auth.isOwner ? '' : ' — only the owner can change them' }}.</template>
        <template #content>
          <form class="settings-form" novalidate @submit.prevent="saveSettings">
            <Message v-if="settingsForm.message.value" severity="error" class="mb">{{ settingsForm.message.value }}</Message>
            <div class="field">
              <label for="homeCurrency">Home currency</label>
              <InputText id="homeCurrency" v-model="settings.homeCurrency" maxlength="3" :disabled="!auth.isOwner" :invalid="!!settingsForm.errors.homeCurrency" class="short" />
              <small v-if="settingsForm.errors.homeCurrency" class="field-error">{{ settingsForm.errors.homeCurrency }}</small>
            </div>
            <div class="field">
              <label for="timeZone">Time zone</label>
              <InputText id="timeZone" v-model="settings.timeZone" :disabled="!auth.isOwner" :invalid="!!settingsForm.errors.timeZone" />
              <small v-if="settingsForm.errors.timeZone" class="field-error">{{ settingsForm.errors.timeZone }}</small>
              <small v-else class="field-hint">Decides when "today" starts. Nepal is Asia/Kathmandu.</small>
            </div>
            <div class="field">
              <label for="budgetMonthMode">Budget month</label>
              <Select id="budgetMonthMode" v-model="settings.budgetMonthMode" :options="monthModes" option-label="label" option-value="value" :disabled="!auth.isOwner" />
            </div>
            <div v-if="settings.budgetMonthMode === 'FromDay'" class="field">
              <label for="startDay">Starts on day</label>
              <InputNumber v-model="settings.budgetMonthStartDay" input-id="startDay" :min="1" :max="28" show-buttons :disabled="!auth.isOwner" :invalid="!!settingsForm.errors.budgetMonthStartDay" class="short" />
              <small v-if="settingsForm.errors.budgetMonthStartDay" class="field-error">{{ settingsForm.errors.budgetMonthStartDay }}</small>
            </div>
            <div class="field switch-field">
              <ToggleSwitch v-model="settings.includeLoansInNetWorth" input-id="loans" :disabled="!auth.isOwner" />
              <label for="loans">Count money lent to others in net worth</label>
            </div>
            <Button v-if="auth.isOwner" type="submit" label="Save settings" :loading="settingsForm.saving.value" :disabled="settingsForm.saving.value" />
          </form>
        </template>
      </Card>
    </template>

    <Dialog :visible="!!newInvite" modal header="Invite code" :style="{ width: '24rem' }" @update:visible="newInvite = null">
      <p>Give this code to the person joining. They enter it on <strong>Create account</strong>.</p>
      <div class="code">{{ newInvite?.code }}</div>
      <p class="muted small">Works once, until {{ newInvite ? new Date(newInvite.expiresAt).toLocaleString() : '' }}. It won't be shown again.</p>
      <template #footer>
        <Button label="Copy" icon="pi pi-copy" outlined @click="copyCode" />
        <Button label="Done" @click="newInvite = null" />
      </template>
    </Dialog>
  </div>
</template>

<style scoped>
.household-tab {
  display: grid;
  gap: 1rem;
  padding-top: 0.5rem;
}

.card-title {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.inline-form {
  display: flex;
  gap: 0.75rem;
  align-items: flex-start;
  max-width: 32rem;
}

.inline-form .field {
  margin-bottom: 0;
}

.grow {
  flex: 1;
}

.value {
  margin: 0;
}

.muted {
  color: var(--p-text-muted-color);
}

.small {
  font-size: 0.8125rem;
}

.ml {
  margin-left: 0.375rem;
}

.row-actions {
  display: flex;
  justify-content: flex-end;
  flex-wrap: wrap;
}

.invites h4 {
  margin: 1.25rem 0 0.5rem;
}

.invite-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  font-size: 0.875rem;
}

.settings-form {
  max-width: 28rem;
}

.short {
  max-width: 8rem;
}

.switch-field {
  flex-direction: row;
  align-items: center;
  gap: 0.75rem;
}

.switch-field > label {
  font-weight: 400;
}

.code {
  font-family: ui-monospace, 'Cascadia Code', monospace;
  font-size: 2rem;
  font-weight: 700;
  letter-spacing: 0.15em;
  text-align: center;
  padding: 1rem;
  border-radius: var(--tt-radius);
  background: var(--p-content-hover-background);
  margin: 1rem 0;
}

.mb {
  margin-bottom: 1rem;
}
</style>
