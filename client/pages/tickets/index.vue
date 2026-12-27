<template>
  <UiStack gap="lg" data-testid="client-tickets">
    <UiPageHeroBand
      :title="$t('client.tickets.title')"
      :description="$t('client.tickets.subtitle')"
      :eyebrow="$t('rdPages.tickets.eyebrow')"
      :icon="MessageSquare"
      :actions="headerActions"
    >
      <UiHeroMetric
        :label="$t('rdPages.tickets.open')"
        :value="waitingCount"
        :icon="MessageSquare"
        :tone="waitingCount ? UiTone.Info : UiTone.Default"
        :hint="waitingCount ? $t('rdPages.tickets.openHint') : $t('rdPages.tickets.allQuiet')"
        :pulse="waitingCount > 0"
        :loading="store.ticketsLoading"
        testid="tickets-metric-open"
      />
      <UiHeroMetric
        :label="$t('rdPages.tickets.answered')"
        :value="answeredCount"
        :icon="MessageCircleReply"
        :tone="answeredCount ? UiTone.Primary : UiTone.Default"
        :hint="answeredCount ? $t('rdPages.tickets.answeredHint') : undefined"
        :pulse="answeredCount > 0"
        :loading="store.ticketsLoading"
        testid="tickets-metric-answered"
      />
      <UiHeroMetric
        :label="$t('rdPages.tickets.closed')"
        :value="store.tickets.length - openTickets.length"
        :icon="CheckCircle2"
        :tone="UiTone.Success"
        :loading="store.ticketsLoading"
        testid="tickets-metric-closed"
      />
      <UiHeroMetric
        :label="$t('rdPages.tickets.replies')"
        :value="replyTotal"
        :icon="MessagesSquare"
        :tone="UiTone.Secondary"
        :loading="store.ticketsLoading"
        testid="tickets-metric-replies"
      />
    </UiPageHeroBand>

    <UiTabs v-model="activeTab" :tabs="tabs" />

    <UiRowsSkeleton v-if="store.ticketsLoading" cards :rows="4" testid="tickets-loading" />

    <!-- Not a customer account. Checked before the failure branch: this is a state the
         API reported, not a fault, and it carries its own explanation and a way out. -->
    <ClientNoProfileNotice v-else-if="store.clientProfileMissing" />

    <!-- Failed. Checked before the empty state, which a failure is otherwise
         indistinguishable from: the list is empty either way. -->
    <UiErrorPanel
      v-else-if="store.ticketsError"
      :message="store.ticketsError"
      retryable
      testid="tickets-error"
      @retry="store.fetchTickets(true)"
    />

    <UiCard v-else-if="!filteredTickets.length" class="relative overflow-hidden animate-rise">
      <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/15 blur-3xl" />
      <UiEmptyState :icon="MessageSquare" :title="$t('client.tickets.empty')" :description="$t('rdPages.tickets.emptyHint')">
        <UiButton variant="primary" :to="CLIENT_TICKET_NEW_PATH" class="shadow-glow-primary" data-testid="tickets-open-cta">
          <Plus :size="16" :stroke-width="2" class="mr-2" />
          {{ $t('client.tickets.create') }}
        </UiButton>
      </UiEmptyState>
    </UiCard>

    <UiStack v-else gap="sm" data-testid="tickets-list">
      <ClientSupportTicketRow
        v-for="(ticket, index) in filteredTickets"
        :key="ticket.id"
        :ticket="ticket"
        :class="riseClass(index)"
      />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Support ticket list: a hero with the headline figures (waiting for staff, answered by staff, closed, replies in
 * all), filter tabs (all / open / closed) over the client's tickets, each row a card linking to the
 * ticket, rising in one after another. Loading, missing-profile and failure states come from the
 * client store.
 */
import { CLIENT_TICKET_NEW_PATH } from '~/constants/clientRoutes'
import { CheckCircle2, MessageCircleReply, MessageSquare, MessagesSquare, Plus } from 'lucide-vue-next'
import { riseClass } from '~/utils/ui/rowMotion'
import { useClientStore } from '~/stores/client'
import { ListFilter } from '~/types/listfilter'
import { TicketStatus } from '~/types/ticketstatus'
import type { UiHeaderAction } from '~/types/uiheaderaction'
import { isTicketOpen } from '~/utils/ticketOpen'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.tickets.title')

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The client store that owns the ticket list and its loading and failure state. */
const store = useClientStore()

await useAsyncData('client-tickets', () => store.fetchTickets(true))

/** The active filter tab, a `ListFilter` value (a string so the tab bar can v-model it). */
const activeTab = ref<string>(ListFilter.All)

/** The header's one action: opening a ticket. */
const headerActions = computed<UiHeaderAction[]>(() => [
  { key: 'open-new', label: t('client.tickets.create'), icon: Plus, to: CLIENT_TICKET_NEW_PATH, primary: true, testid: 'tickets-open-new' },
])

/** How many tickets wait for staff. An answered ticket is not one: it is counted by `answeredCount` alone. */
const waitingCount = computed(() => store.tickets.filter((ticket) => ticket.status === TicketStatus.Open).length)

/** The tickets not closed: the Open tab, and what the Closed figure is counted against. */
const openTickets = computed(() => store.tickets.filter(isTicketOpen))

/** How many tickets staff answered and now wait for the client. */
const answeredCount = computed(() => store.tickets.filter((ticket) => ticket.status === TicketStatus.AwaitingReply).length)

/** Replies across every ticket. */
const replyTotal = computed(() => store.tickets.reduce((sum, ticket) => sum + (ticket.replyCount ?? 0), 0))

/** The filter tabs, each with the number of tickets it holds. */
const tabs = computed(() => [
  { value: ListFilter.All, label: t('client.tickets.tabAll'), badge: store.tickets.length },
  { value: ListFilter.Current, label: t('client.tickets.tabOpen'), badge: openTickets.value.length },
  { value: ListFilter.Finished, label: t('client.tickets.tabClosed') },
])

/** The tickets the active tab shows: open means anything not closed. */
const filteredTickets = computed(() => {
  if (activeTab.value === ListFilter.Current) {
    return openTickets.value
  }
  if (activeTab.value === ListFilter.Finished) {
    return store.tickets.filter((ticket) => !isTicketOpen(ticket))
  }
  return store.tickets
})
</script>
