<template>
  <ClientDashboardListCard
    :title="$t('client.dashboard.recentTickets')"
    :loading="store.ticketsLoading"
    :empty="!store.tickets.length"
    :empty-icon="MessageSquare"
    :empty-text="$t('client.dashboard.noTickets')"
    empty-testid="dashboard-tickets-empty"
    testid="dashboard-tickets"
  >
    <template #action>
      <NuxtLink
        :to="localePath(CLIENT_TICKET_NEW_PATH)"
        class="group inline-flex items-center gap-1 text-[13px] font-semibold text-rd-accent"
        data-testid="dashboard-ticket-new"
      >
        <Plus :size="14" :stroke-width="2.2" class="transition-transform duration-200 group-hover:rotate-90" aria-hidden="true" />
        {{ $t('client.tickets.create') }}
      </NuxtLink>
    </template>

    <template #empty-action>
      <NuxtLink
        :to="localePath(CLIENT_TICKET_NEW_PATH)"
        class="rd-chip"
        data-testid="dashboard-ticket-open"
      >
        <LifeBuoy :size="15" :stroke-width="1.9" aria-hidden="true" />
        {{ $t('client.tickets.create') }}
      </NuxtLink>
    </template>

    <ClientDashboardListRow
      v-for="ticket in store.tickets.slice(0, 4)"
      :key="ticket.id"
      :to="clientTicketPath(ticket.id)"
      :testid="`dashboard-ticket-${ticket.id}`"
    >
      <UiBlock as="span" class="flex min-w-0 flex-1 items-center gap-3">
        <UiBlock as="span" class="grid h-8 w-8 shrink-0 place-items-center rounded-[9px] bg-tint-blue text-status-blue transition-transform duration-200 group-hover:scale-110" aria-hidden="true">
          <LifeBuoy :size="15" :stroke-width="2" />
        </UiBlock>
        <UiBlock as="span" class="min-w-0">
          <b class="block truncate text-[13px] font-semibold text-rd-text group-hover:text-rd-accent">{{ ticket.subject }}</b>
          <UiBlock as="span" class="block truncate text-xs text-rd-faint">{{ ticket.departmentName }}</UiBlock>
        </UiBlock>
      </UiBlock>
      <ClientStatusBadge :status="ticket.status" class="flex-shrink-0" />
    </ClientDashboardListRow>
  </ClientDashboardListCard>
</template>

<script setup lang="ts">
/**
 * The dashboard's "Recent Tickets" card in the redesigned look: the latest four support tickets with their department
 * and status, a link to open a new one beside the caption, shimmering rows while loading, and an invitation to open the
 * first ticket when there is none.
 */
import { CLIENT_TICKET_NEW_PATH, clientTicketPath } from '~/constants/clientRoutes'
import { LifeBuoy, MessageSquare, Plus } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'

/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()
</script>
