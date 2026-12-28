<template>
  <UiCard data-testid="domain-role-contacts">
    <UiCardHeader :title="$t('client.domains.roleContacts.title')" :icon="Users" />

    <UiAlert variant="info" :icon-size="16" class="mb-5" data-testid="domain-role-contacts-note">
      {{ $t('client.domains.roleContacts.shareNote') }}
    </UiAlert>

    <UiStack v-if="roleContactsError" gap="sm" data-testid="domain-role-contacts-failed">
      <UiAlert variant="error" :icon-size="16">{{ roleContactsError }}</UiAlert>
      <UiStack direction="row">
        <UiButton size="sm" variant="subtle" data-testid="domain-role-contacts-retry" @click="load">
          <RotateCw :size="14" :stroke-width="2" class="mr-1.5" />
          {{ $t('common.retry') }}
        </UiButton>
      </UiStack>
    </UiStack>

    <UiStack v-else-if="!form" gap="sm" data-testid="domain-role-contacts-loading">
      <UiSkeleton v-for="i in 6" :key="i" shape="block" class="h-10" />
    </UiStack>

    <UiForm
      v-else
      data-testid="domain-role-contacts-form"
      :error="roleContactsSaveError"
      :success="success"
      spacing="lg"
      @submit="save"
    >
      <UiStack v-for="role in ROLES" :key="role" gap="sm" :data-testid="`domain-role-contacts-${role}`">
        <UiHeading :level="3">{{ $t(`client.domains.roleContacts.${role}`) }}</UiHeading>
        <UiText size="sm" tone="muted">{{ $t(`client.domains.roleContacts.${role}Hint`) }}</UiText>
        <UiAlert
          v-if="!roleContacts?.[role]"
          variant="warning"
          :icon-size="16"
          :data-testid="`domain-role-contacts-${role}-unsaved`"
        >
          {{ $t(hasProfile ? 'client.domains.roleContacts.prefilled' : 'client.domains.roleContacts.empty') }}
        </UiAlert>
        <ClientContactPersonFields
          :model-value="form[role]"
          :errors="personErrors(roleContactsFieldErrors, role)"
          :disabled="!canManage || roleContactsSaving"
          :testid="`domain-role-contact-${role}`"
          @update:model-value="edit(role, $event)"
        />
        <UiCheckbox
          :model-value="form[role].shareWithRegistry"
          :label="$t('client.domains.roleContacts.share')"
          :description="$t('client.domains.roleContacts.shareHint')"
          :disabled="!canManage || roleContactsSaving"
          :testid="`domain-role-contact-${role}-share`"
          @update:model-value="edit(role, { shareWithRegistry: $event })"
        />
        <UiCheckbox
          :model-value="form[role].publishInWhois"
          :label="$t('client.domains.roleContacts.publish')"
          :description="$t('client.domains.roleContacts.publishHint')"
          :disabled="!canManage || roleContactsSaving"
          :testid="`domain-role-contact-${role}-publish`"
          @update:model-value="edit(role, { publishInWhois: $event })"
        />
      </UiStack>

      <template v-if="canManage" #actions>
        <UiButton
          type="button"
          size="sm"
          variant="ghost"
          :disabled="roleContactsSaving"
          data-testid="domain-role-contacts-cancel"
          @click="cancel"
        >
          {{ $t('common.cancel') }}
        </UiButton>
        <UiButton
          variant="primary"
          type="submit"
          size="sm"
          :loading="roleContactsSaving"
          data-testid="domain-role-contacts-save"
        >
          <Save v-if="!roleContactsSaving" :size="14" :stroke-width="2" class="mr-1.5" />
          {{ $t('common.save') }}
        </UiButton>
      </template>
    </UiForm>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * DomainRoleContactsPanel: the administrative, technical and financial contacts of a domain, each
 * with what the person agreed to. The registrar gets the ones that may be shared with the next save
 * of the registrant. A role with no saved contact starts from the account's profile, with nothing
 * agreed to, and says it is not saved yet. A failed read shows no form, so
 * saved contacts cannot be overwritten by a guess. Reading, saving and the API's refusal belong to
 * the domains store.
 */
import { computed, onMounted, ref } from 'vue'
import { RotateCw, Save, Users } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import { useClientStore } from '~/stores/client'
import { useDomainsStore } from '~/stores/domains'
import { DomainActionOutcome } from '~/types/domainactionoutcome'
import { DomainContactRole } from '~/types/domaincontactrole'
import type { ClientUser } from '~/types/clientuser'
import type { DomainRoleContact, DomainRoleContacts, DomainRoleContactsInput } from '~/types/domainrolecontacts'
import { Permission } from '~/types/permission'
import { personErrors, personFromProfile } from '~/utils/contactPerson'

/** Translates a key into the active locale. */
const { t } = useI18n()

/** Props of DomainRoleContactsPanel. */
interface Props {
  /** The id of the domain. */
  domainId: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** The domains store: the stored contacts, the in-flight flag and the refusals. */
const store = useDomainsStore()
/** Reactive state of the store this component renders. */
const { roleContacts, roleContactsError, roleContactsSaving, roleContactsSaveError, roleContactsFieldErrors } = storeToRefs(store)

/** The signed-in person, for their permissions. */
const client = useClientStore()

/** The roles in the order they are shown. */
const ROLES = Object.values(DomainContactRole)

/** The people as edited; null until the stored contacts are read. */
const form = ref<DomainRoleContactsInput | null>(null)

/** The people as loaded or last saved, so Cancel can restore them. */
const baseline = ref<DomainRoleContactsInput | null>(null)

/** The account's profile the unsaved roles start from; null when it could not be read. */
const profile = ref<ClientUser | null>(null)

/** Whether the account's profile could be read to pre-fill the unsaved roles. */
const hasProfile = ref(false)

/** The confirmation shown after a successful save. */
const success = ref('')

/** Whether the signed-in person may change the contacts. */
const canManage = computed(() => client.mayDo(Permission.ManageDomainSettings))

/**
 * Copies the people, so editing the form never changes the baseline or the store.
 *
 * @param people - The person of every role.
 * @returns The copy.
 */
const copy = (people: DomainRoleContactsInput): DomainRoleContactsInput => ({
  administrative: { ...people.administrative },
  technical: { ...people.technical },
  financial: { ...people.financial },
})

/**
 * Takes a stored contact into the form, or the profile with nothing agreed to when none is stored.
 *
 * @param stored - The stored contact of the role; null when there is none.
 * @returns What the form starts from.
 */
const startFrom = (stored: DomainRoleContact | null): DomainRoleContact => {
  const { firstName, lastName, phone, email } = stored ?? personFromProfile(profile.value)
  return {
    firstName,
    lastName,
    phone,
    email,
    shareWithRegistry: stored?.shareWithRegistry ?? false,
    publishInWhois: stored?.publishInWhois ?? false,
  }
}

/**
 * Applies an edit of one role.
 *
 * @param role - The role that was edited.
 * @param change - The fields that changed.
 */
const edit = (role: DomainContactRole, change: Partial<DomainRoleContact>): void => {
  if (form.value) {
    form.value[role] = { ...form.value[role], ...change }
  }
}

/**
 * Fills the form and its baseline from the stored contacts, the profile standing in for a role with none.
 *
 * @param stored - The stored contacts.
 */
const fill = (stored: DomainRoleContacts): void => {
  hasProfile.value = profile.value !== null
  baseline.value = {
    administrative: startFrom(stored.administrative),
    technical: startFrom(stored.technical),
    financial: startFrom(stored.financial),
  }
  form.value = copy(baseline.value)
}

/**
 * Reads the contacts and the profile, then fills the form. A failed read of the contacts leaves no
 * form; the store holds the sentence.
 *
 * @returns Resolves when the read has ended.
 */
const load = async (): Promise<void> => {
  form.value = null
  success.value = ''
  const [stored, account] = await Promise.all([store.loadRoleContacts(props.domainId), store.loadPrimaryProfile()])
  profile.value = account
  if (stored) {
    fill(stored)
  }
}

/** Restores the form to its loaded or last saved values. */
const cancel = (): void => {
  if (baseline.value) {
    form.value = copy(baseline.value)
  }
  success.value = ''
  store.clearRoleContactsRefusal()
}

/**
 * Saves the three contacts through the store and shows what was stored.
 *
 * @returns Resolves when the attempt has ended.
 */
const save = async (): Promise<void> => {
  // Enter in a field submits the form even where no Save button is drawn.
  if (!canManage.value || !form.value || roleContactsSaving.value) {
    return
  }
  success.value = ''
  if (await store.saveRoleContacts(props.domainId, copy(form.value)) === DomainActionOutcome.Done && roleContacts.value) {
    fill(roleContacts.value)
    success.value = t('client.domains.roleContacts.saved')
  }
}

onMounted(load)
</script>
