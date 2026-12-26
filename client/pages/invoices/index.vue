<template>
  <UiStack gap="lg" data-testid="client-invoices">
    <UiPageHeroBand
      :title="$t('client.invoices.title')"
      :description="$t('client.invoices.subtitle')"
      :eyebrow="$t('rdPages.invoices.eyebrow')"
      :icon="FileText"
    >
      <UiHeroMetric
        :label="$t('rdPages.invoices.outstanding')"
        :value="outstandingValue"
        :format="outstandingFormat"
        :icon="Wallet"
        :tone="outstanding.length ? UiTone.Warning : UiTone.Success"
        :hint="outstanding.length ? $t('rdPages.invoices.toPay', { count: outstanding.length }) : $t('rdPages.invoices.allSettled')"
        :pulse="outstanding.length > 0"
        :loading="store.invoicesLoading"
        testid="invoices-metric-outstanding"
      />
      <UiHeroMetric
        :label="$t('rdPages.invoices.overdue')"
        :value="overdueCount"
        :icon="AlarmClock"
        :tone="overdueCount ? UiTone.Danger : UiTone.Default"
        :hint="overdueCount ? $t('rdPages.invoices.overdueHint') : undefined"
        :pulse="overdueCount > 0"
        :loading="store.invoicesLoading"
        testid="invoices-metric-overdue"
      />
      <UiHeroMetric
        :label="$t('rdPages.invoices.paid')"
        :value="paidCount"
        :icon="CheckCircle2"
        :tone="UiTone.Success"
        :loading="store.invoicesLoading"
        testid="invoices-metric-paid"
      />
      <UiHeroMetric
        :label="$t('rdPages.invoices.total')"
        :value="store.invoices.length"
        :icon="FileText"
        :tone="UiTone.Primary"
        :loading="store.invoicesLoading"
        testid="invoices-metric-total"
      />
    </UiPageHeroBand>

    <UiTabs v-model="activeTab" :tabs="tabs" />

    <UiAlert v-if="paymentStore.pdfError" variant="error" data-testid="invoices-pdf-error">{{ paymentStore.pdfError }}</UiAlert>

    <UiRowsSkeleton v-if="store.invoicesLoading" testid="invoices-loading" />

    <!-- Not a customer account. Checked before the failure branch: this is a state the
         API reported, not a fault, and it carries its own explanation and a way out. -->
    <ClientNoProfileNotice v-else-if="store.clientProfileMissing" />

    <!-- Failed. Checked before the table, whose empty state a failure is otherwise
         indistinguishable from: the list is empty either way. -->
    <UiErrorPanel
      v-else-if="store.invoicesError"
      :message="store.invoicesError"
      retryable
      testid="invoices-error"
      @retry="store.fetchInvoices(true)"
    />

    <UiTable
      v-else
      scrollable
      :label="$t('client.invoices.title')"
      :columns="6"
      :empty="!filteredInvoices.length"
      :empty-text="$t('client.invoices.empty')"
      :empty-description="$t('rdPages.invoices.emptyHint')"
      :empty-icon="FileText"
      class="rounded-panel shadow-elevation-card"
      data-testid="invoices-table"
    >
      <template #head>
        <UiTableHead>
          <UiTableRow :hoverable="false">
            <UiTableTh>{{ $t('client.invoices.colHash') }}</UiTableTh>
            <UiTableTh>{{ $t('client.invoices.colDate') }}</UiTableTh>
            <UiTableTh>{{ $t('client.invoices.colDueDate') }}</UiTableTh>
            <UiTableTh align="right">{{ $t('client.invoices.colAmount') }}</UiTableTh>
            <UiTableTh align="center">{{ $t('client.invoices.colStatus') }}</UiTableTh>
            <UiTableTh actions />
          </UiTableRow>
        </UiTableHead>
      </template>
      <UiTableBody>
        <UiTableRow
          v-for="(invoice, index) in filteredInvoices"
          :key="invoice.id"
          group
          :to="invoicePath(invoice.id)"
          :class="[riseClass(index), isOverdue(invoice) && OVERDUE_EDGE]"
          :data-testid="`invoice-row-${invoice.id}`"
        >
          <UiTableTd>
            <UiStack direction="row" align="center" gap="sm">
              <UiTile
                :icon="invoice.isCreditTopUp ? Wallet : FileText"
                :tone="isOverdue(invoice) ? UiTone.Danger : UiTone.Primary"
                size="md"
                class="transition-transform duration-base ease-spring group-hover:scale-110"
              />
              <UiText :as="UiTextTag.Span" size="sm" weight="semibold" class="font-mono tabular-nums">#{{ invoice.id }}</UiText>
            </UiStack>
          </UiTableTd>
          <UiTableTd>
            <UiText :as="UiTextTag.Span" size="sm" tone="subtle">{{ formatDate(invoice.invoiceDate) }}</UiText>
          </UiTableTd>
          <UiTableTd>
            <UiText :as="UiTextTag.Span" size="sm" :tone="isOverdue(invoice) ? 'danger' : 'subtle'" :weight="isOverdue(invoice) ? 'medium' : 'normal'">
              {{ formatDate(invoice.dueDate) }}
            </UiText>
          </UiTableTd>
          <UiTableTd align="right">
            <UiText :as="UiTextTag.Span" size="sm" weight="semibold" class="tabular-nums">{{ formatCurrency(invoice.total, { code: invoice.currency }) }}</UiText>
          </UiTableTd>
          <UiTableTd align="center">
            <ClientStatusBadge :status="invoice.status" />
          </UiTableTd>
          <UiTableTd align="right">
            <UiRowActions :actions="rowActions(invoice)" :testid="`invoice-actions-${invoice.id}`" />
          </UiTableTd>
        </UiTableRow>
      </UiTableBody>
    </UiTable>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Invoice list: a hero with the headline figures (what is still owed, how much of it is late, how
 * many are paid, how many in all), filter tabs (all / unpaid / paid) over the client's invoices with
 * amount, dates and status, each row opening the invoice and offering view, PDF, print and pay in its
 * menu. The rows rise in one after another; a late invoice carries a red edge. Loading,
 * missing-profile and failure states come from the client store.
 */
import { clientInvoicePath, clientInvoicePayPath } from '~/constants/clientRoutes'
import { AlarmClock, CheckCircle2, CreditCard, Download, Eye, FileText, Printer, Wallet } from 'lucide-vue-next'
import { riseClass } from '~/utils/ui/rowMotion'
import { useClientStore } from '~/stores/client'
import { useInvoicePaymentStore } from '~/stores/invoicepayment'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { UiRowAction } from '~/types/uirowaction'
import { ListFilter } from '~/types/listfilter'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { isInvoiceAwaitingPayment, isInvoiceDownloadable, isInvoiceOutstanding, isInvoiceOverdue as isOverdue, isInvoicePaid } from '~/utils/invoice'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.invoices.title')

/** Translates a key into the active locale. */
const { t } = useI18n()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** The client store that owns the invoice list and its loading and failure state. */
const store = useClientStore()

/** The invoice payment store that downloads and prints an invoice's PDF. */
const paymentStore = useInvoicePaymentStore()

await useAsyncData('client-invoices', () => store.fetchInvoices(true))

/** The red leading edge of a late invoice's row. */
const OVERDUE_EDGE = 'shadow-[inset_3px_0_0_var(--rd-bad)]'

/** The active filter tab, a `ListFilter` value (a string so the tab bar can v-model it). */
const activeTab = ref<string>(ListFilter.All)

/**
 * The invoices that still have money owing, late ones and those awaiting a payment in flight (a bank
 * transfer still to make) included, so the hero never says "All settled" beside them (#1686).
 */
const outstanding = computed(() => store.invoices.filter(isInvoiceAwaitingPayment))

/** How many invoices are late. */
const overdueCount = computed(() => store.invoices.filter(invoice => isOverdue(invoice)).length)

/** How many invoices are paid. */
const paidCount = computed(() => store.invoices.filter(isInvoicePaid).length)

/**
 * The one currency every owing invoice is in, or null when they are in several (or there are none):
 * amounts in different currencies cannot be added up, so the hero then counts the invoices instead.
 */
const outstandingCurrency = computed<string | null>(() => {
  const codes = new Set(outstanding.value.map(invoice => invoice.currency))
  return codes.size === 1 ? [...codes][0] ?? null : null
})

/** The outstanding figure: the amount still owed in one currency, or the number of owing invoices. */
const outstandingValue = computed(() => (outstandingCurrency.value === null
  ? outstanding.value.length
  : outstanding.value.reduce((sum, invoice) => sum + invoice.amountDue, 0)))

/** How the outstanding figure is written: as money when it is an amount, as a count otherwise. */
const outstandingFormat = computed(() => {
  const code = outstandingCurrency.value
  return code === null ? undefined : (value: number): string => formatCurrency(value, { code })
})

/**
 * The filter tabs.
 *
 * The unpaid tab means "still owed", not "status is literally Unpaid". There is no Overdue
 * tab, so counting the status alone would leave overdue invoices reachable only from All,
 * hiding them from the customer who came here to see what they owe, and from the dashboard
 * card that links straight to this tab. The paid tab carries no count.
 */
const tabs = computed(() => [
  { value: ListFilter.All, label: t('client.invoices.tabAll'), badge: store.invoices.length },
  { value: ListFilter.Current, label: t('client.invoices.tabUnpaid'), badge: outstanding.value.length },
  { value: ListFilter.Finished, label: t('client.invoices.tabPaid') },
])

/** The rows the active tab shows. The unpaid tab spans both owing statuses; see {@link tabs}. */
const filteredInvoices = computed(() => {
  if (activeTab.value === ListFilter.Current) {
    return outstanding.value
  }
  if (activeTab.value === ListFilter.Finished) {
    return store.invoices.filter(isInvoicePaid)
  }
  return store.invoices
})

/**
 * The page of one invoice, with the active locale's prefix.
 *
 * @param id - Invoice id.
 * @returns The path the row and its View action open.
 */
const invoicePath = (id: number): string => localePath(clientInvoicePath(id))

/**
 * The actions of one invoice row: view, the PDF to download or print once issued, and pay while money is owed.
 *
 * @param invoice - The invoice the row shows.
 * @returns The actions of the row's menu, in menu order.
 */
const rowActions = (invoice: ClientInvoice): UiRowAction[] => {
  const id = String(invoice.id)
  const actions: UiRowAction[] = [{ key: 'view', label: t('common.view'), icon: Eye, to: invoicePath(invoice.id) }]
  if (isInvoiceDownloadable(invoice)) {
    actions.push(
      { key: 'download', label: t('client.invoices.downloadPdf'), icon: Download, onSelect: () => paymentStore.downloadInvoicePdf(id) },
      { key: 'print', label: t('common.print'), icon: Printer, onSelect: () => paymentStore.printInvoicePdf(id) },
    )
  }
  if (isInvoiceOutstanding(invoice)) {
    actions.push({ key: 'pay', label: t('client.invoices.pay'), icon: CreditCard, to: localePath(clientInvoicePayPath(id)) })
  }
  return actions
}
</script>
