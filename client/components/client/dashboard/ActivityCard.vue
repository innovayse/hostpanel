<template>
  <UiBlock class="rd-card p-4 sm:p-5" data-testid="dashboard-activity">
    <UiBlock class="mb-2 flex items-center justify-between gap-3">
      <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('rdShell.dashboard.activity.title') }}</UiText>
      <NuxtLink
        v-if="store.mayDo(Permission.ViewPayInvoices)"
        :to="localePath(CLIENT_INVOICES_PATH)"
        class="rd-card-action text-[13px] font-semibold text-rd-accent"
        data-testid="dashboard-activity-all"
      >
        {{ $t('rdShell.dashboard.activity.all') }}
      </NuxtLink>
    </UiBlock>

    <UiBlock v-if="loading" class="flex flex-col gap-3 py-1">
      <UiBlock v-for="index in 3" :key="index" class="flex items-center gap-3">
        <UiBlock class="rd-shimmer h-10 w-10 shrink-0 !rounded-lg" />
        <UiBlock class="flex flex-1 flex-col gap-1.5">
          <UiBlock class="rd-shimmer h-3 w-3/4" />
          <UiBlock class="rd-shimmer h-2.5 w-1/3" />
        </UiBlock>
      </UiBlock>
    </UiBlock>

    <UiText v-else-if="!events.length" :as="UiTextTag.P" size="sm" tone="inherit" class="py-4 text-rd-muted" data-testid="dashboard-activity-empty">
      {{ $t('rdShell.dashboard.activity.empty') }}
    </UiText>

    <UiStack v-else :as="UiStackTag.Ol" gap="none">
      <UiStack v-for="(event, index) in events" :key="event.key" :as="UiStackTag.Li" gap="none" class="relative">
        <UiBlock
          v-if="index < events.length - 1"
          as="span"
          class="absolute bottom-[-2px] left-[15px] top-[42px] w-px bg-rd-line"
          aria-hidden="true"
        />
        <NuxtLink
          :to="localePath(event.to)"
          class="group flex gap-3 rounded-lg py-2.5 transition-colors"
          :data-testid="`dashboard-activity-${event.key}`"
        >
          <UiBlock as="span" class="grid h-10 w-10 shrink-0 place-items-center rounded-[9px] transition-transform duration-200 group-hover:scale-110" :class="event.toneClass" aria-hidden="true">
            <component :is="event.icon" :size="15" :stroke-width="2" />
          </UiBlock>
          <UiBlock as="span" class="min-w-0">
            <b class="block truncate text-[13px] font-semibold text-rd-text group-hover:text-rd-accent">{{ event.title }}</b>
            <UiBlock as="span" class="block text-xs text-rd-faint">{{ event.meta }}</UiBlock>
          </UiBlock>
        </NuxtLink>
      </UiStack>
    </UiStack>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's timeline, "what happened": the latest invoices (paid or issued), tickets and service orders the
 * store already holds, merged newest first into one list of five, each a link to the record. Nothing is fetched here;
 * the sections the person may not see stay out because the store never loads them.
 */
import type { Component } from 'vue'
import { CheckCircle2, FileText, LifeBuoy, Server } from 'lucide-vue-next'
import { clientInvoicePath, clientServicePath, clientTicketPath, CLIENT_INVOICES_PATH } from '~/constants/clientRoutes'
import { useClientStore } from '~/stores/client'
import { Permission } from '~/types/permission'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { isInvoiceOutstanding } from '~/utils/invoice'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** One line of the timeline. */
interface ActivityEvent {
  /** Stable key. */
  key: string
  /** What happened. */
  title: string
  /** When, and a detail. */
  meta: string
  /** When it happened (ISO 8601), for the order. */
  at: string
  /** Where the line leads. */
  to: string
  /** Lucide icon. */
  icon: Component
  /** Tint of the icon tile. */
  toneClass: string
}

/** How many lines the timeline shows. */
const LIMIT = 5

/** Translator for the lines. */
const { t } = useI18n()

/** Client store: the invoices, tickets and services the lines come from. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** Whether the first load of the sections is still running and nothing is in yet. */
const loading = computed(() =>
  (store.invoicesLoading || store.ticketsLoading || store.servicesLoading)
  && !store.invoices.length && !store.tickets.length && !store.services.length)

/** The merged timeline, newest first. */
const events = computed<ActivityEvent[]>(() => {
  const list: ActivityEvent[] = []
  for (const invoice of store.invoices) {
    const paid = !isInvoiceOutstanding(invoice) && Boolean(invoice.paidAt)
    const at = (paid ? invoice.paidAt : invoice.invoiceDate || invoice.createdAt) ?? invoice.createdAt
    list.push({
      key: `invoice-${invoice.id}`,
      title: paid ? t('rdShell.dashboard.activity.invoicePaid', { id: invoice.id }) : t('rdShell.dashboard.activity.invoiceIssued', { id: invoice.id }),
      meta: `${formatDate(at)} · ${formatCurrency(invoice.total, { code: invoice.currency })}`,
      at,
      to: clientInvoicePath(invoice.id),
      icon: paid ? CheckCircle2 : FileText,
      toneClass: paid ? 'bg-rd-ok/12 text-rd-ok' : 'bg-rd-warn/12 text-rd-warn',
    })
  }
  for (const ticket of store.tickets) {
    const at = ticket.lastReplyAt ?? ticket.createdAt
    list.push({
      key: `ticket-${ticket.id}`,
      title: t('rdShell.dashboard.activity.ticket', { subject: ticket.subject }),
      meta: [formatDate(at), ticket.departmentName].filter(Boolean).join(' · '),
      at,
      to: clientTicketPath(ticket.id),
      icon: LifeBuoy,
      toneClass: 'bg-rd-info/12 text-rd-info',
    })
  }
  for (const service of store.services) {
    list.push({
      key: `service-${service.id}`,
      title: t('rdShell.dashboard.activity.serviceOrdered', { name: service.productName }),
      meta: [formatDate(service.createdAt), service.domain].filter(Boolean).join(' · '),
      at: service.createdAt,
      to: clientServicePath(service.id),
      icon: Server,
      toneClass: 'bg-rd-accent/12 text-rd-accent-ink',
    })
  }
  return list
    .filter(event => Boolean(event.at))
    .sort((a, b) => b.at.localeCompare(a.at))
    .slice(0, LIMIT)
})
</script>
