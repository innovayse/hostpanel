<script setup lang="ts">
/**
 * The administrative, technical and financial contacts of a domain, read only.
 *
 * Each says what the person agreed to: only a contact that may be shared goes to the registrar, with the next change of the
 * registrant. A contact the client has not saved reads "Not provided". A refused read shows the API's sentence with a retry,
 * inside the card only.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiSkeletonBar from '@/components/ui/UiSkeletonBar.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { formatDate } from '@/lib/format'
import type { DomainRoleContact, DomainRoleContacts } from '@/types/domain'
import { UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import { ROLE_CONTACT_LABELS } from '@/views/ClientDomainDetailView.schema'

/** Props for DomainRoleContacts. */
const props = defineProps<{
  /** The contacts, or null while they are not read. */
  contacts: DomainRoleContacts | null
  /** Whether the read is running. */
  loading: boolean
  /** The API's sentence of a refused read, null when none. */
  error: string | null
}>()

const emit = defineEmits<{
  /** Emitted when the operator asks to read the contacts again. */
  retry: []
}>()

const { t } = useI18n()

/** One row of the card: the role, its caption and the saved contact, null when there is none. */
interface RoleRow {
  /** The role, as the API names it. */
  role: keyof DomainRoleContacts
  /** Locale key of the caption. */
  label: string
  /** The saved contact, or null. */
  contact: DomainRoleContact | null
}

/** The three rows, in the order of the captions. */
const rows = computed<RoleRow[]>(() =>
  (Object.keys(ROLE_CONTACT_LABELS) as (keyof DomainRoleContacts)[]).map((role) => ({
    role,
    label: ROLE_CONTACT_LABELS[role],
    contact: props.contacts?.[role] ?? null,
  })),
)
</script>

<template>
  <UiErrorState
    v-if="error"
    :message="error"
    :loading="loading"
    testid="client-domain-contacts-error"
    @retry="emit('retry')"
  />
  <UiStack v-else data-testid="client-domain-contacts">
    <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm" data-testid="client-domain-contacts-note">
      {{ t('clients.clientDomainDetail.roleContactsNote') }}
    </UiText>
    <UiStack v-for="row in rows" :key="row.role" :gap="UiGap.Xs" :data-testid="`client-domain-contact-${row.role}`">
      <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
        {{ t(row.label) }}
      </UiText>
      <UiSkeletonBar v-if="loading || contacts === null" class="h-4 w-2/3 rounded-md" aria-hidden="true" />
      <template v-else-if="row.contact">
        <UiText>{{ row.contact.firstName }} {{ row.contact.lastName }}</UiText>
        <UiText class="break-all">{{ row.contact.email }}</UiText>
        <UiText>{{ row.contact.phone }}</UiText>
        <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm" :data-testid="`client-domain-contact-${row.role}-share`">
          {{ row.contact.shareConsentAt
            ? t('clients.clientDomainDetail.contactShared', { date: formatDate(row.contact.shareConsentAt) })
            : t('clients.clientDomainDetail.contactNotShared') }}
        </UiText>
        <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm" :data-testid="`client-domain-contact-${row.role}-publish`">
          {{ t(row.contact.publishInWhois
            ? 'clients.clientDomainDetail.contactPublished'
            : 'clients.clientDomainDetail.contactNotPublished') }}
        </UiText>
      </template>
      <UiText v-else :tone="UiTextTone.Muted">
        {{ t('clients.clientDomainDetail.notProvided') }}
      </UiText>
    </UiStack>
  </UiStack>
</template>
