<template>
  <UiCard v-if="offered.length" :title="$t('client.profile.consents.title')" data-testid="account-consents">
    <UiStack gap="md">
      <UiText size="sm" tone="muted" data-testid="account-consents-intro">
        {{ $t('client.profile.consents.intro') }}
      </UiText>

      <UiStack
        v-for="row in offered"
        :key="row.addressKind"
        gap="xs"
        :data-testid="`account-consent-${row.addressKind}`"
      >
        <UiStack direction="row" align="center" justify="between" gap="md">
          <UiStack gap="none" class="min-w-0">
            <UiText size="sm" class="font-medium">{{ $t(KIND_TEXT[row.addressKind].label) }}</UiText>
            <UiText size="xs" tone="muted">{{ $t(KIND_TEXT[row.addressKind].description) }}</UiText>
          </UiStack>
          <UiToggle
            :model-value="row.granted"
            :label="$t(KIND_TEXT[row.addressKind].label)"
            :loading="savingKind === row.addressKind"
            :disabled="!canToggle(row)"
            :testid="`account-consent-toggle-${row.addressKind}`"
            @update:model-value="onToggle(row.addressKind, $event)"
          />
        </UiStack>

        <UiText v-if="!row.hasAddress" size="xs" tone="muted" :data-testid="`account-consent-hint-${row.addressKind}`">
          {{ $t(KIND_TEXT[row.addressKind].missing) }}
        </UiText>
        <UiText v-else-if="changedAt(row)" size="xs" tone="muted" :data-testid="`account-consent-when-${row.addressKind}`">
          {{ changedAt(row) }}
        </UiText>

        <UiAlert
          v-if="feedback?.kind === row.addressKind"
          :variant="feedback.failed ? UiAlertVariant.Error : UiAlertVariant.Success"
          :data-testid="`account-consent-${feedback.failed ? 'failed' : 'saved'}-${row.addressKind}`"
        >
          {{ feedback.failed ? feedback.message : $t('client.profile.consents.saved') }}
        </UiAlert>
      </UiStack>

      <UiText size="xs" tone="muted" data-testid="account-consents-optout">
        {{ $t('client.profile.consents.optOutNow') }}
      </UiText>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ProfileConsents: the "Notification channels" consent block.
 *
 * One switch per kind of address the deployment offers (phone, email). Each switch saves at once with
 * its own request, apart from the profile form, shows whether the save worked, and shows when consent
 * was last given or withdrawn. The block is not rendered when no kind is offered or the consents
 * cannot be read.
 *
 * @module components/account/ProfileConsents
 */

import { computed, onMounted, ref } from 'vue'
import { useClientApi } from '~/composables/apis/useClientApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import { NotificationAddressKind } from '~/types/notificationaddresskind'
import type { NotificationConsent } from '~/types/notificationconsent'
import { formatDateTime } from '~/utils/formatDate'
import { UiAlertVariant } from '~/utils/ui/enums'

/** The outcome of the last change, shown under the switch it belongs to. */
interface Feedback {
  /** The kind of address whose switch was changed. */
  kind: NotificationAddressKind
  /** Whether the change was refused. */
  failed: boolean
  /** The refusal sentence; empty when the change worked. */
  message: string
}

/** Locale keys of the words of each kind of address. */
const KIND_TEXT: Record<NotificationAddressKind, { label: string, description: string, missing: string, changed: string }> = {
  [NotificationAddressKind.Phone]: {
    label: 'client.profile.consents.phone',
    description: 'client.profile.consents.phoneDesc',
    missing: 'client.profile.consents.noPhone',
    changed: 'client.profile.consents.phoneChanged'
  },
  [NotificationAddressKind.Email]: {
    label: 'client.profile.consents.email',
    description: 'client.profile.consents.emailDesc',
    missing: 'client.profile.consents.noEmail',
    changed: 'client.profile.consents.emailChanged'
  }
}

/** Translator for the timestamp sentences. */
const { t } = useI18n()
/** The consent endpoints. */
const { fetchNotificationConsents, updateNotificationConsent } = useClientApi()

/** Every consent the backend reported, offered or not. */
const consents = ref<NotificationConsent[]>([])
/** The kind whose change is being saved; null when none is. */
const savingKind = ref<NotificationAddressKind | null>(null)
/** The outcome of the last change; null before any. */
const feedback = ref<Feedback | null>(null)

/** The kinds the deployment offers, in the order the backend lists them. */
const offered = computed<NotificationConsent[]>(() => consents.value.filter(consent => consent.offered))

onMounted(async () => {
  try {
    consents.value = await fetchNotificationConsents()
  } catch {
    // Without the list there is nothing to offer; the profile stays usable and the block stays hidden.
    consents.value = []
  }
})

/**
 * Words the latest change of one consent: given or withdrawn, and when. A consent withdrawn because the
 * address changed says so, since the client did not switch it off themselves and must opt in again for
 * the new address.
 *
 * @param consent - The consent to describe.
 * @returns The sentence, or an empty string when consent was never changed.
 */
const changedAt = (consent: NotificationConsent): string => {
  if (consent.granted && consent.grantedAt) {
    return t('client.profile.consents.grantedOn', { date: formatDateTime(consent.grantedAt) })
  }
  if (!consent.granted && consent.addressChangedAt) {
    return t(KIND_TEXT[consent.addressKind].changed, { date: formatDateTime(consent.addressChangedAt) })
  }
  if (!consent.granted && consent.revokedAt) {
    return t('client.profile.consents.revokedOn', { date: formatDateTime(consent.revokedAt) })
  }
  return ''
}

/**
 * Whether a switch can be used now. Turning it on needs an address of the kind (the backend refuses an
 * opt-in that would cover nothing); turning it off never does, so a consent that is on can always be withdrawn.
 *
 * @param consent - The consent behind the switch.
 * @returns True when the switch accepts a click.
 */
const canToggle = (consent: NotificationConsent): boolean =>
  savingKind.value === null && (consent.hasAddress || consent.granted)

/**
 * Saves one switch at once. The switch stays where it was until the backend answers; a refusal
 * leaves it there and says why.
 *
 * @param kind - The kind of address whose switch was clicked.
 * @param granted - The state the reader asked for.
 * @returns Resolves when the request has ended.
 */
const onToggle = async (kind: NotificationAddressKind, granted: boolean): Promise<void> => {
  savingKind.value = kind
  feedback.value = null
  try {
    consents.value = await updateNotificationConsent({ addressKind: kind, granted })
    feedback.value = { kind, failed: false, message: '' }
  } catch (e: unknown) {
    feedback.value = { kind, failed: true, message: apiErrorMessage(e) }
  } finally {
    savingKind.value = null
  }
}
</script>
