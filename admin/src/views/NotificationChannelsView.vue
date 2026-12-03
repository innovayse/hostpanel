<script setup lang="ts">
/**
 * Notification channels: one card per installed plugin that delivers staff notifications. In its card staff pick the
 * language of the channel's messages and tick the events it receives, save the choices, and send a test message that
 * shows how the delivery ended. The "Clients" part of a card picks how the channel reaches clients (no one, by phone or
 * by e-mail) and which events it sends them; clients are only messaged after they opt in in the client portal. Under
 * the cards the delivery history lists the messages of every channel, paged and narrowed by channel and status, with a
 * retry on the rows that may be queued again. A channel whose plugin is off or misconfigured stays editable and carries
 * a hint that leads to the Integrations page. With no channel plugin installed the screen explains that one is
 * installed from Plugins. The cards are one column on a phone and two from the tablet width up; the event ticks wrap
 * with the card.
 */
import { computed, onMounted, reactive, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiCheckbox from '@/components/ui/UiCheckbox.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiEmptyState from '@/components/ui/UiEmptyState.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiField from '@/components/ui/UiField.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiRowActions from '@/components/ui/UiRowActions.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiSkeletonBar from '@/components/ui/UiSkeletonBar.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableHead from '@/components/ui/UiTableHead.vue'
import UiTableHeader from '@/components/ui/UiTableHeader.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import UiText from '@/components/ui/UiText.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { EMPTY_VALUE, formatDateTime } from '@/lib/format'
import { deliveryTone, isChannelDirty, outcomeTone, withKind } from '@/lib/notificationChannels'
import { Icon } from '@/lib/icons'
import { ownValue } from '@/lib/ownLookup'
import { AppRoute } from '@/lib/routes'
import { schemaHeader } from '@/lib/schemaHeader'
import { useNotificationChannelsStore } from '@/stores/notificationChannels'
import { NotificationClientAddressKind, NotificationDeliveryStatus } from '@/types/notificationChannel'
import type {
  NotificationChannel,
  NotificationChannelSettings,
  NotificationDelivery,
  NotificationTestResult,
} from '@/types/notificationChannel'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiAlignItems, UiDirection, UiGap, UiWidth } from '@/utils/ui/layout'
import type { UiMenuAction } from '@/utils/ui/menu'
import type { UiSelectOption } from '@/utils/ui/select'
import { UiCardRole } from '@/utils/ui/table'
import { UiLabelVariant, UiTextSize, UiTextTag, UiTextTone } from '@/utils/ui/text'
import schema from '@/views/NotificationChannelsView.schema'

const { t } = useI18n()

/** Notification channels store: the channels, the kinds and languages to choose from, and the refusal sentences. */
const store = useNotificationChannelsStore()

/** The result toast for a save or a refused request. */
const toast = useOutcomeToast()

/** The choices being edited, by plugin id; each entry starts as a copy of the stored channel. */
const drafts = reactive<Record<string, NotificationChannelSettings>>({})

/** How the last test of each channel ended, by plugin id. */
const results = reactive(new Map<string, NotificationTestResult>())

/** True until the first read has finished: the cards draw as placeholders. */
const reading = computed<boolean>(() => !store.loaded && store.error === null)

/** The languages as options of the select, each named in the interface language. */
const localeOptions = computed<UiSelectOption<string>[]>(() =>
  store.locales.map((locale) => ({ value: locale, label: languageName(locale) })),
)

/** Select value that stands for "no one" and "any": the selects need a value where the API has none. */
const NONE = ''

/**
 * The name of a delivery status.
 *
 * @param status - Status the API sent.
 * @returns The localized name.
 */
const statusLabel = (status: NotificationDeliveryStatus): string => t(`notificationChannels.history.statuses.${status}`)

/** How a channel reaches clients as options of the select: not at all, by phone or by e-mail. */
const clientAddressOptions = computed<UiSelectOption<string>[]>(() => [
  { value: NONE, label: t('notificationChannels.clients.none'), muted: true },
  { value: NotificationClientAddressKind.Phone, label: t('notificationChannels.clients.phone') },
  { value: NotificationClientAddressKind.Email, label: t('notificationChannels.clients.email') },
])

/** The channels as options of the history's channel filter. */
const channelFilterOptions = computed<UiSelectOption<string>[]>(() => [
  { value: NONE, label: t('notificationChannels.history.allChannels'), muted: true },
  ...store.channels.map((channel) => ({ value: channel.pluginId, label: channel.name })),
])

/** The delivery statuses as options of the history's status filter. */
const statusFilterOptions = computed<UiSelectOption<string>[]>(() => [
  { value: NONE, label: t('notificationChannels.history.allStatuses'), muted: true },
  ...Object.values(NotificationDeliveryStatus).map((status) => ({ value: status, label: statusLabel(status) })),
])

/** Locale key of the name of each language the panel knows. */
const LANGUAGE_NAME_KEYS: Readonly<Record<string, string>> = {
  'en': 'notificationChannels.languages.en',
  'ru': 'notificationChannels.languages.ru',
  'hy': 'notificationChannels.languages.hy',
  'de': 'notificationChannels.languages.de',
  'es': 'notificationChannels.languages.es',
}

/** Locale key of the name of each event kind the panel knows. */
const KIND_LABEL_KEYS: Readonly<Record<string, string>> = {
  'order.created': 'notificationChannels.kinds.order.created.label',
  'invoice.paid': 'notificationChannels.kinds.invoice.paid.label',
  'invoice.overdue': 'notificationChannels.kinds.invoice.overdue.label',
  'ticket.opened': 'notificationChannels.kinds.ticket.opened.label',
  'ticket.client_replied': 'notificationChannels.kinds.ticket.client_replied.label',
  'service.suspended': 'notificationChannels.kinds.service.suspended.label',
  'service.provisioning_failed': 'notificationChannels.kinds.service.provisioning_failed.label',
  'domain.registration_failed': 'notificationChannels.kinds.domain.registration_failed.label',
  'contact.message': 'notificationChannels.kinds.contact.message.label',
}

/** Locale key of the one-line help of each event kind the panel knows. */
const KIND_HINT_KEYS: Readonly<Record<string, string>> = {
  'order.created': 'notificationChannels.kinds.order.created.hint',
  'invoice.paid': 'notificationChannels.kinds.invoice.paid.hint',
  'invoice.overdue': 'notificationChannels.kinds.invoice.overdue.hint',
  'ticket.opened': 'notificationChannels.kinds.ticket.opened.hint',
  'ticket.client_replied': 'notificationChannels.kinds.ticket.client_replied.hint',
  'service.suspended': 'notificationChannels.kinds.service.suspended.hint',
  'service.provisioning_failed': 'notificationChannels.kinds.service.provisioning_failed.hint',
  'domain.registration_failed': 'notificationChannels.kinds.domain.registration_failed.hint',
  'contact.message': 'notificationChannels.kinds.contact.message.hint',
}

/** Locale key of the name of each event kind as a client reads it. */
const CLIENT_KIND_LABEL_KEYS: Readonly<Record<string, string>> = {
  'invoice.paid': 'notificationChannels.clientKinds.invoice.paid',
  'invoice.overdue': 'notificationChannels.clientKinds.invoice.overdue',
  'service.suspended': 'notificationChannels.clientKinds.service.suspended',
  'ticket.staff_replied': 'notificationChannels.clientKinds.ticket.staff_replied',
}

/**
 * The name of a language in the interface language.
 *
 * @param locale - Language code the API sent.
 * @returns The localized name, or the code itself when no name is shipped for it.
 */
const languageName = (locale: string): string => {
  const key = ownValue(LANGUAGE_NAME_KEYS, locale)
  return key === undefined ? locale : t(key)
}

/**
 * The name of an event kind.
 *
 * @param kind - Kind the API sent.
 * @returns The localized label, or the kind itself when none is shipped for it.
 */
const kindLabel = (kind: string): string => {
  const key = ownValue(KIND_LABEL_KEYS, kind)
  return key === undefined ? kind : t(key)
}

/**
 * The name of an event kind as a client reads it.
 *
 * @param kind - Kind the API sent.
 * @returns The localized client-facing label, or the kind itself when none is shipped for it.
 */
const clientKindLabel = (kind: string): string => {
  const key = ownValue(CLIENT_KIND_LABEL_KEYS, kind)
  return key === undefined ? kind : t(key)
}

/**
 * The one-line help under an event kind.
 *
 * @param kind - Kind the API sent.
 * @returns The localized help, or an empty string when none is shipped for it.
 */
const kindHint = (kind: string): string => {
  const key = ownValue(KIND_HINT_KEYS, kind)
  return key === undefined ? '' : t(key)
}

/**
 * A copy of the stored choices of a channel, to edit.
 *
 * @param channel - The channel.
 * @returns Its language, client address kind and kinds.
 */
const settingsOf = (channel: NotificationChannel): NotificationChannelSettings => ({
  locale: channel.locale,
  eventKinds: [...channel.eventKinds],
  clientAddressKind: channel.clientAddressKind,
  clientEventKinds: [...channel.clientEventKinds],
})

/**
 * The draft of a channel.
 *
 * @param channel - The channel.
 * @returns Its draft; the stored choices when none is being edited yet.
 */
const draftOf = (channel: NotificationChannel): NotificationChannelSettings =>
  drafts[channel.pluginId] ?? settingsOf(channel)

/**
 * Whether a channel has edits that are not saved.
 *
 * @param channel - The channel.
 * @returns True when its draft differs from the stored choices.
 */
const dirty = (channel: NotificationChannel): boolean => isChannelDirty(draftOf(channel), channel)

/**
 * Ticks or unticks one event of a channel in its draft.
 *
 * @param channel - The channel.
 * @param kind - The event kind.
 * @param on - Whether it is now ticked.
 */
const setKind = (channel: NotificationChannel, kind: string, on: boolean): void => {
  const draft = draftOf(channel)
  drafts[channel.pluginId] = { ...draft, eventKinds: withKind(draft.eventKinds, store.kinds, kind, on) }
}

/**
 * Ticks or unticks one client event of a channel in its draft.
 *
 * @param channel - The channel.
 * @param kind - The event kind.
 * @param on - Whether it is now ticked.
 */
const setClientKind = (channel: NotificationChannel, kind: string, on: boolean): void => {
  const draft = draftOf(channel)
  drafts[channel.pluginId] = { ...draft, clientEventKinds: withKind(draft.clientEventKinds, store.clientKinds, kind, on) }
}

/**
 * Picks how a channel reaches clients in its draft.
 *
 * @param channel - The channel.
 * @param value - The address kind, or the empty value for no one.
 */
const setClientAddressKind = (channel: NotificationChannel, value: string): void => {
  drafts[channel.pluginId] = {
    ...draftOf(channel),
    clientAddressKind: value === NONE ? null : (value as NotificationClientAddressKind),
  }
}

/**
 * Picks the language of a channel in its draft.
 *
 * @param channel - The channel.
 * @param locale - The language code.
 */
const setLocale = (channel: NotificationChannel, locale: string): void => {
  drafts[channel.pluginId] = { ...draftOf(channel), locale }
}

/**
 * Throws a channel's edits away.
 *
 * @param channel - The channel.
 */
const discard = (channel: NotificationChannel): void => {
  drafts[channel.pluginId] = settingsOf(channel)
}

/**
 * Saves a channel's draft and tells how it went.
 *
 * @param channel - The channel.
 */
const save = async (channel: NotificationChannel): Promise<void> => {
  const saved = await store.save(channel.pluginId, draftOf(channel))
  if (saved) {
    toast.show(t('notificationChannels.saved', { name: channel.name }), false)
  } else if (store.actionError) {
    toast.show(store.actionError, true)
  }
}

/**
 * The outcome of the last test message of a channel, as a list the template can loop over.
 *
 * @param pluginId - Id of the channel's plugin.
 * @returns The outcome, or an empty list when no test has been sent since the page opened.
 */
const testResults = (pluginId: string): NotificationTestResult[] => {
  const result = results.get(pluginId)
  return result === undefined ? [] : [result]
}

/**
 * Sends a test message through a channel and shows how it ended under the channel's buttons.
 *
 * @param channel - The channel.
 */
const sendTest = async (channel: NotificationChannel): Promise<void> => {
  results.delete(channel.pluginId)
  const result = await store.sendTest(channel.pluginId)
  if (result === null) {
    toast.show(store.actionError ?? t('notificationChannels.testRefused'), true)
    return
  }
  results.set(channel.pluginId, result)
  toast.show(t(`notificationChannels.outcomes.${result.outcome}`), outcomeTone(result.outcome) === 'danger')
}

// The drafts follow the stored channels: first read, and the read-back after each save.
watch(() => store.channels, (channels) => {
  for (const channel of channels) {
    drafts[channel.pluginId] = settingsOf(channel)
  }
}, { immediate: true })

/** The history's channel filter as the select's value. */
const channelFilter = computed<string>(() => store.pluginFilter ?? NONE)

/** The history's status filter as the select's value. */
const statusFilter = computed<string>(() => store.statusFilter ?? NONE)

/**
 * Narrows the history to a channel.
 *
 * @param value - The channel's plugin id, or the empty value for every channel.
 */
const filterChannel = (value: string): void => {
  void store.setFilters(value === NONE ? null : value, store.statusFilter)
}

/**
 * Narrows the history to a status.
 *
 * @param value - The status, or the empty value for every status.
 */
const filterStatus = (value: string): void => {
  void store.setFilters(store.pluginFilter, value === NONE ? null : (value as NotificationDeliveryStatus))
}

/**
 * The name of a channel by its plugin id.
 *
 * @param pluginId - Id of the channel's plugin.
 * @returns The channel's name, or the id when the channel is not installed any more.
 */
const channelName = (pluginId: string): string => store.channels.find((channel) => channel.pluginId === pluginId)?.name ?? pluginId

/**
 * The row actions of a delivery: a retry where the API allows one.
 *
 * @param delivery - The delivery.
 * @returns The actions of the row; none when it may not be queued again.
 */
const rowActions = (delivery: NotificationDelivery): UiMenuAction[] =>
  delivery.canRetry
    ? [{
        label: t('shared.retry'),
        icon: Icon.Refresh,
        disabled: store.retryingId !== null,
        testid: `notification-delivery-${delivery.id}-retry`,
        /**
         * Queues the failed delivery for another attempt.
         *
         * @returns Nothing the menu reads.
         */
        onSelect: () => { void retry(delivery) },
      }]
    : []

/**
 * Queues a delivery again and tells how it went.
 *
 * @param delivery - The delivery.
 */
const retry = async (delivery: NotificationDelivery): Promise<void> => {
  const queued = await store.retryDelivery(delivery.id)
  if (queued) {
    toast.show(t('notificationChannels.history.retried'), false)
  } else if (store.actionError) {
    toast.show(store.actionError, true)
  }
}

onMounted(() => {
  void store.fetchChannels()
  void store.fetchDeliveries()
})
</script>

<template>
  <UiStack data-testid="notification-channels-view">
    <UiPageHeader v-bind="schemaHeader(schema, t)" />

    <UiErrorState
      v-if="store.error"
      :message="store.error"
      :loading="store.loading"
      testid="notification-channels-error"
      @retry="store.fetchChannels()"
    />

    <UiGrid v-else-if="reading" :columns="2" aria-busy="true" data-testid="notification-channels-loading">
      <UiCard v-for="placeholder in 2" :key="placeholder" padding="md">
        <UiStack :gap="UiGap.Md" aria-hidden="true">
          <UiSkeletonBar :width="UiWidth.Md" class="h-5 rounded" />
          <UiSkeletonBar :width="UiWidth.Full" class="h-9 rounded" />
          <UiSkeletonBar :width="UiWidth.TwoThirds" class="h-4 rounded" />
          <UiSkeletonBar :width="UiWidth.Full" class="h-4 rounded" />
          <UiSkeletonBar :width="UiWidth.Sm" class="h-9 rounded" />
        </UiStack>
      </UiCard>
    </UiGrid>

    <UiCard v-else-if="store.channels.length === 0" padding="md" data-testid="notification-channels-empty">
      <UiEmptyState :title="t('notificationChannels.empty.title')" :description="t('notificationChannels.empty.description')">
        <template #actions>
          <UiLink :to="AppRoute.Plugins" :variant="UiButtonVariant.Secondary" :action="UiActionKind.Open" data-testid="notification-channels-plugins-link">
            {{ t('notificationChannels.empty.action') }}
          </UiLink>
        </template>
      </UiEmptyState>
    </UiCard>

    <UiGrid v-else :columns="2" data-testid="notification-channels-list">
      <UiCard v-for="channel in store.channels" :key="channel.pluginId" padding="md" :data-testid="`notification-channel-${channel.pluginId}`">
        <UiStack :gap="UiGap.Md">
          <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :gap="UiGap.Sm" wrap>
            <UiHeading :level="2" variant="card" class="min-w-0 break-words">
              {{ channel.name }}
            </UiHeading>
            <UiBadge v-if="!channel.available" tone="warning" dot :data-testid="`notification-channel-${channel.pluginId}-unavailable`">
              {{ t('notificationChannels.unavailable') }}
            </UiBadge>
          </UiStack>

          <UiAlert v-if="!channel.available" variant="warning" :data-testid="`notification-channel-${channel.pluginId}-hint`">
            {{ t('notificationChannels.unavailableHint') }}
            <UiLink :to="AppRoute.Integrations">
              {{ t('notificationChannels.openIntegrations') }}
            </UiLink>
          </UiAlert>

          <UiField :label="t('notificationChannels.language')" :hint="t('notificationChannels.languageHint')">
            <template #default="{ id }">
              <UiSelect
                :id="id"
                :model-value="draftOf(channel).locale"
                :options="localeOptions"
                :placeholder="t('notificationChannels.language')"
                :data-testid="`notification-channel-${channel.pluginId}-locale`"
                @update:model-value="setLocale(channel, $event)"
              />
            </template>
          </UiField>

          <fieldset class="m-0 flex min-w-0 flex-col gap-3 border-0 p-0">
            <legend class="mb-2 p-0 text-[0.8125rem] text-text-muted">
              {{ t('notificationChannels.events') }}
            </legend>
            <UiLabel
              v-for="kind in store.kinds"
              :key="kind"
              :variant="UiLabelVariant.Inline"
              class="items-start"
              :data-testid="`notification-channel-${channel.pluginId}-kind-${kind}`"
            >
              <UiCheckbox
                class="mt-0.5"
                :model-value="draftOf(channel).eventKinds.includes(kind)"
                :aria-label="kindLabel(kind)"
                @update:model-value="setKind(channel, kind, Boolean($event))"
              />
              <UiStack :gap="UiGap.None" class="min-w-0">
                <UiText :as="UiTextTag.Span" :size="UiTextSize.Sm" :tone="UiTextTone.Primary">{{ kindLabel(kind) }}</UiText>
                <UiText v-if="kindHint(kind)" :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Muted">{{ kindHint(kind) }}</UiText>
              </UiStack>
            </UiLabel>
          </fieldset>

          <fieldset class="m-0 flex min-w-0 flex-col gap-3 border-0 p-0" :data-testid="`notification-channel-${channel.pluginId}-clients`">
            <legend class="mb-2 p-0 text-[0.8125rem] text-text-muted">
              {{ t('notificationChannels.clients.title') }}
            </legend>
            <UiField :label="t('notificationChannels.clients.reachBy')" :hint="t('notificationChannels.clients.hint')">
              <template #default="{ id }">
                <UiSelect
                  :id="id"
                  :model-value="draftOf(channel).clientAddressKind ?? NONE"
                  :options="clientAddressOptions"
                  :placeholder="t('notificationChannels.clients.reachBy')"
                  :data-testid="`notification-channel-${channel.pluginId}-client-address`"
                  @update:model-value="setClientAddressKind(channel, $event)"
                />
              </template>
            </UiField>
            <UiLabel
              v-for="kind in store.clientKinds"
              :key="kind"
              :variant="UiLabelVariant.Inline"
              class="items-start"
              :data-testid="`notification-channel-${channel.pluginId}-client-kind-${kind}`"
            >
              <UiCheckbox
                class="mt-0.5"
                :model-value="draftOf(channel).clientEventKinds.includes(kind)"
                :disabled="draftOf(channel).clientAddressKind === null"
                :aria-label="clientKindLabel(kind)"
                @update:model-value="setClientKind(channel, kind, Boolean($event))"
              />
              <UiText :as="UiTextTag.Span" :size="UiTextSize.Sm" :tone="UiTextTone.Primary" class="min-w-0">{{ clientKindLabel(kind) }}</UiText>
            </UiLabel>
          </fieldset>

          <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" wrap>
            <UiButton
              :variant="UiButtonVariant.Primary"
              :action="UiActionKind.Save"
              :loading="store.savingId === channel.pluginId"
              :disabled="!dirty(channel) || store.savingId !== null"
              :data-testid="`notification-channel-${channel.pluginId}-save`"
              @click="save(channel)"
            >
              {{ t('shared.save') }}
            </UiButton>
            <UiButton
              :variant="UiButtonVariant.Ghost"
              :action="UiActionKind.Cancel"
              :disabled="!dirty(channel)"
              :data-testid="`notification-channel-${channel.pluginId}-discard`"
              @click="discard(channel)"
            >
              {{ t('shared.cancel') }}
            </UiButton>
            <UiButton
              :variant="UiButtonVariant.Secondary"
              :action="UiActionKind.Test"
              :loading="store.testingId === channel.pluginId"
              :disabled="store.testingId !== null || dirty(channel)"
              :data-testid="`notification-channel-${channel.pluginId}-test`"
              @click="sendTest(channel)"
            >
              {{ t('notificationChannels.sendTest') }}
            </UiButton>
          </UiStack>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Xs">
            {{ t('notificationChannels.testHint') }}
          </UiText>

          <UiAlert
            v-for="(result, index) in testResults(channel.pluginId)"
            :key="index"
            :variant="outcomeTone(result.outcome)"
            :data-testid="`notification-channel-${channel.pluginId}-result`"
          >
            {{ t(`notificationChannels.outcomes.${result.outcome}`) }}
            <UiText v-if="result.reason" :as="UiTextTag.Code" :size="UiTextSize.Xs" class="ml-1 break-all font-mono">{{ result.reason }}</UiText>
          </UiAlert>
        </UiStack>
      </UiCard>
    </UiGrid>

    <!-- Delivery history: every message of every channel, newest first -->
    <UiStack v-if="store.loaded && store.channels.length > 0" :gap="UiGap.Md" data-testid="notification-history">
      <UiHeading :level="2" variant="card">
        {{ t('notificationChannels.history.title') }}
      </UiHeading>
      <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
        {{ t('notificationChannels.history.subtitle') }}
      </UiText>

      <UiGrid :columns="2" data-testid="notification-history-filters">
        <UiField :label="t('notificationChannels.history.channel')">
          <template #default="{ id }">
            <UiSelect
              :id="id"
              :model-value="channelFilter"
              :options="channelFilterOptions"
              :placeholder="t('notificationChannels.history.channel')"
              data-testid="notification-history-filter-channel"
              @update:model-value="filterChannel"
            />
          </template>
        </UiField>
        <UiField :label="t('shared.status')">
          <template #default="{ id }">
            <UiSelect
              :id="id"
              :model-value="statusFilter"
              :options="statusFilterOptions"
              :placeholder="t('shared.status')"
              data-testid="notification-history-filter-status"
              @update:model-value="filterStatus"
            />
          </template>
        </UiField>
      </UiGrid>

      <UiErrorState
        v-if="store.historyError"
        :message="store.historyError"
        :loading="store.historyLoading"
        testid="notification-history-error"
        @retry="store.fetchDeliveries()"
      />
      <UiDataTable
        v-else
        :density="UiTableDensity.Comfortable"
        :loading="store.historyLoading"
        :empty="store.deliveries.length === 0"
        :empty-text="t('notificationChannels.history.empty')"
        :page="store.page"
        :total="store.totalCount"
        :page-size="store.pageSize"
        pagination-testid="notification-history-pagination"
        data-testid="notification-history-table"
        @update:page="store.setPage"
      >
        <UiTableHead>
          <UiTableRow>
            <UiTableHeader :card-role="UiCardRole.Title">{{ t('notificationChannels.history.event') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.channel') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.audience') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.reference') }}</UiTableHeader>
            <UiTableHeader :card-role="UiCardRole.Badge">{{ t('shared.status') }}</UiTableHeader>
            <UiTableHeader numeric>{{ t('notificationChannels.history.attempts') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.error') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.created') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.completed') }}</UiTableHeader>
            <UiTableHeader>{{ t('notificationChannels.history.text') }}</UiTableHeader>
            <UiTableHeader actions />
          </UiTableRow>
        </UiTableHead>
        <UiTableBody>
          <UiTableRow v-for="delivery in store.deliveries" :key="delivery.id" hoverable :data-testid="`notification-delivery-${delivery.id}`">
            <UiTableCell strong>{{ kindLabel(delivery.kind) }}</UiTableCell>
            <UiTableCell>{{ channelName(delivery.pluginId) }}</UiTableCell>
            <UiTableCell>{{ t(`notificationChannels.history.audiences.${delivery.audience}`) }}</UiTableCell>
            <UiTableCell muted>{{ delivery.reference ?? EMPTY_VALUE }}</UiTableCell>
            <UiTableCell>
              <UiBadge :tone="deliveryTone(delivery.status)" small :data-testid="`notification-delivery-${delivery.id}-status`">
                {{ statusLabel(delivery.status) }}
              </UiBadge>
            </UiTableCell>
            <UiTableCell numeric>{{ delivery.attempts }}</UiTableCell>
            <UiTableCell muted>
              <UiText v-if="delivery.lastErrorCode" :as="UiTextTag.Code" :size="UiTextSize.Xs" class="break-all font-mono">{{ delivery.lastErrorCode }}</UiText>
              <template v-else>{{ EMPTY_VALUE }}</template>
            </UiTableCell>
            <UiTableCell muted>{{ formatDateTime(delivery.createdAt) }}</UiTableCell>
            <UiTableCell muted>{{ formatDateTime(delivery.completedAt) }}</UiTableCell>
            <UiTableCell :data-testid="`notification-delivery-${delivery.id}-text`">
              <UiText v-if="delivery.text !== null" :as="UiTextTag.Span" class="whitespace-pre-wrap">{{ delivery.text }}</UiText>
              <UiText v-else :as="UiTextTag.Span" :tone="UiTextTone.Muted" class="italic">{{ t('notificationChannels.history.notKept') }}</UiText>
            </UiTableCell>
            <UiTableCell actions>
              <UiRowActions :actions="rowActions(delivery)" />
            </UiTableCell>
          </UiTableRow>
        </UiTableBody>
      </UiDataTable>
    </UiStack>
  </UiStack>
</template>
