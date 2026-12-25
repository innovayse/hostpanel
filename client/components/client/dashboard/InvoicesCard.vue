<template>
  <ClientDashboardListCard
    :title="$t('client.dashboard.recentInvoices')"
    :loading="store.invoicesLoading"
    :empty="!store.invoices.length"
    :empty-icon="FileText"
    :empty-text="$t('client.dashboard.noInvoices')"
    empty-testid="dashboard-invoices-empty"
    testid="dashboard-invoices"
  >
    <template #action>
      <NuxtLink
        :to="localePath(CLIENT_INVOICES_PATH)"
        class="group rd-card-action"
        data-testid="dashboard-invoices-all"
      >
        {{ $t('client.dashboard.viewAll') }}
        <ArrowRight :size="14" :stroke-width="2" class="transition-transform duration-200 group-hover:translate-x-0.5" aria-hidden="true" />
      </NuxtLink>
    </template>

    <ClientDashboardListRow
      v-for="invoice in store.invoices.slice(0, 4)"
      :key="invoice.id"
      :to="clientInvoicePath(invoice.id)"
      :testid="`dashboard-invoice-${invoice.id}`"
    >
      <UiBlock as="span" class="flex min-w-0 items-center gap-3">
        <UiBlock
as="span"
          class="grid h-10 w-10 shrink-0 place-items-center rounded-[9px] transition-transform duration-200 group-hover:scale-110"
          :class="isInvoiceAwaitingPayment(invoice) ? 'bg-rd-warn/12 text-rd-warn' : 'bg-rd-ok/12 text-rd-ok'"
          aria-hidden="true"
        >
          <component :is="isInvoiceAwaitingPayment(invoice) ? FileText : CheckCircle2" :size="15" :stroke-width="2" />
        </UiBlock>
        <UiBlock as="span" class="min-w-0">
          <b class="block whitespace-nowrap font-mono text-[13px] font-semibold text-rd-text">#{{ invoice.id }}</b>
          <UiBlock as="span" class="block whitespace-nowrap text-xs text-rd-faint">{{ $t('client.dashboard.due') }} {{ formatDate(invoice.dueDate) }}</UiBlock>
        </UiBlock>
      </UiBlock>
      <UiBlock as="span" class="ml-auto flex flex-wrap items-center justify-end gap-x-2 gap-y-1">
        <b class="whitespace-nowrap font-mono text-[13px] font-semibold text-rd-text">{{ formatCurrency(invoice.total, { code: invoice.currency }) }}</b>
        <ClientStatusBadge :status="invoice.status" />
      </UiBlock>
    </ClientDashboardListRow>
  </ClientDashboardListCard>
</template>

<script setup lang="ts">
/**
 * The dashboard's "Recent Invoices" card in the redesigned look: the latest four invoices, each with a tinted tile
 * (amber while it is still to be paid, green once settled), the number, the due date, the total and the status, each
 * opening the invoice. Shimmering rows while loading, an empty state when there is none.
 */
import { CLIENT_INVOICES_PATH, clientInvoicePath } from '~/constants/clientRoutes'
import { ArrowRight, CheckCircle2, FileText } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { isInvoiceAwaitingPayment } from '~/utils/invoice'

/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()
</script>
