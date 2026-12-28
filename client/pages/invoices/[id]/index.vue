<template>
  <UiStack gap="lg">
    <UiBackLink :to="CLIENT_INVOICES_PATH" :label="$t('client.invoices.backTo')" testid="invoice-back" />

    <UiStack v-if="pending">
      <UiSkeleton shape="block" class="h-40 !rounded-panel" />
      <UiRowsSkeleton :rows="3" />
    </UiStack>

    <UiCard v-else-if="error || !invoice" class="animate-rise">
      <UiEmptyState :icon="AlertCircle" :title="$t('client.invoices.notFound')" :description="error || undefined">
        <UiButton :to="CLIENT_INVOICES_PATH" variant="subtle" data-testid="invoice-not-found-back">
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ $t('client.invoices.backTo') }}
        </UiButton>
      </UiEmptyState>
    </UiCard>

    <template v-else>
      <UiHeroFrame data-testid="invoice-header">
        <UiStack direction="row" justify="between" align="start" wrap gap="lg">
          <UiStack direction="row" align="center" class="min-w-0">
            <UiTile :icon="invoice.isCreditTopUp ? Wallet : FileText" size="xl" class="rounded-card bg-gradient-brand text-on-brand shadow-glow-primary" />
            <UiStack gap="none" class="min-w-0">
              <UiStack direction="row" align="center" gap="sm" wrap>
                <UiHeading :level="1" size="section" class="font-display tracking-tight" data-testid="invoice-heading">
                  {{ $t('client.invoices.heading', { id: invoice.id }) }}
                </UiHeading>
                <ClientStatusBadge :status="invoice.status" />
                <UiBadge v-if="invoice.isCreditTopUp" variant="info" rounded data-testid="invoice-top-up-badge">{{ $t('client.credit.topUpInvoice') }}</UiBadge>
              </UiStack>
              <UiText size="sm" tone="muted">{{ $t('client.invoices.issued') }} {{ formatDate(invoice.invoiceDate) }}</UiText>
            </UiStack>
          </UiStack>

          <UiStack direction="row" align="center" gap="sm" wrap>
            <UiButton
              v-if="canDownload"
              variant="secondary"
              :loading="paymentStore.pdfDownloading"
              :hint="$t('client.invoices.downloadPdf')"
              data-testid="invoice-download"
              @click="paymentStore.downloadInvoicePdf(String(route.params.id))"
            >
              <Download :size="16" :stroke-width="2" class="mr-2" />
              {{ $t('common.pdf') }}
            </UiButton>
            <UiButton
              v-if="canDownload"
              variant="secondary"
              :loading="paymentStore.pdfDownloading"
              data-testid="invoice-print"
              @click="paymentStore.printInvoicePdf(String(route.params.id))"
            >
              <Printer :size="16" :stroke-width="2" class="mr-2" />
              {{ $t('common.print') }}
            </UiButton>
            <UiButton
              v-if="isOutstanding"
              variant="primary"
              :to="payPath"
              class="shadow-glow-primary transition duration-base ease-out hover:-translate-y-0.5"
              data-testid="invoice-pay-now"
            >
              <CreditCard :size="16" :stroke-width="2" class="mr-2" />
              {{ $t('client.invoices.pay') }}
            </UiButton>
          </UiStack>
        </UiStack>

        <UiAlert v-if="paymentStore.pdfError" variant="error" class="mt-4" data-testid="invoice-download-error">
          {{ paymentStore.pdfError }}
        </UiAlert>

        <!-- The figures a reader looks for first: what is due, by when, when it was paid and how. -->
        <UiGrid :as="UiGridTag.Dl" cols="4" gap="md" class="mt-6 border-t border-rd-line pt-5">
          <UiDescriptionItem :label="isOutstanding ? $t('rdPages.invoice.amountDue') : $t('client.invoices.total')">
            <UiBlock as="span" :class="['font-display text-2xl font-bold tabular-nums tracking-tight', isOutstanding ? 'text-rd-text' : 'text-rd-ok']" data-testid="invoice-hero-amount">
              {{ money(isOutstanding ? balanceDue(invoice) : invoice.total) }}
            </UiBlock>
          </UiDescriptionItem>
          <UiDescriptionItem :label="$t('client.invoices.dueDate')" :value="formatDate(invoice.dueDate)" :value-class="isOverdue ? '!text-rd-bad font-semibold' : 'font-medium'" />
          <!-- `paidAt` is a moment, not a calendar day, so it is rendered with its time. -->
          <UiDescriptionItem v-if="formatDateTime(invoice.paidAt) !== EMPTY_DATE" :label="$t('client.invoices.datePaid')" :value="formatDateTime(invoice.paidAt)" value-class="font-medium" />
          <UiDescriptionItem :label="$t('client.invoices.paymentMethod')" :value="invoice.paymentMethod ? paymentMethodNames.label(invoice.paymentMethod) : EMPTY_DATE" value-class="font-medium" />
        </UiGrid>
      </UiHeroFrame>

      <!-- The bank details of a transfer the client chose and staff have not confirmed yet. -->
      <UiAlert v-if="paymentStore.bankTransferError" variant="error" data-testid="invoice-bank-transfer-error">
        {{ paymentStore.bankTransferError }}
      </UiAlert>
      <ClientInvoicesBankTransferCard v-if="paymentStore.bankTransfer" :details="paymentStore.bankTransfer" />

      <!-- Refunds the gateway accepted and has not paid out yet. -->
      <ClientInvoicesPendingRefundCard v-if="pendingRefunds.length > 0" :refunds="pendingRefunds" />

      <!-- Pay with the credit balance: offered only while money is owed, the invoice is no top-up and there is credit. -->
      <ClientInvoicesApplyCreditCard :invoice="invoice" @applied="reload" />

      <UiTable scrollable :label="$t('client.invoices.colDescription')" class="rounded-panel shadow-elevation-card" data-testid="invoice-items">
        <UiTableHead>
          <UiTableRow :hoverable="false">
            <UiTableTh>{{ $t('client.invoices.colDescription') }}</UiTableTh>
            <UiTableTh align="right">{{ $t('client.invoices.colAmount') }}</UiTableTh>
          </UiTableRow>
        </UiTableHead>
        <UiTableBody>
          <UiTableRow v-for="(item, index) in invoice.items" :key="item.id" :class="riseClass(index)">
            <UiTableTd>
              <UiStack direction="row" align="start" gap="sm">
                <UiLiveDot :tone="UiTone.Primary" :live="false" class="mt-1.5" />
                <UiStack gap="none" class="min-w-0">
                  <UiText :as="UiTextTag.Span" size="sm">{{ item.description }}</UiText>
                  <UiText
                    v-if="item.discountPercent > 0"
                    :as="UiTextTag.Span"
                    size="xs"
                    tone="success"
                    data-testid="invoice-item-discount"
                  >
                    {{ $t('client.invoices.groupDiscount', { percent: item.discountPercent }) }}
                  </UiText>
                  <UiText
                    v-if="item.taxAmount > 0"
                    :as="UiTextTag.Span"
                    size="xs"
                    tone="muted"
                    data-testid="invoice-item-tax"
                  >
                    {{ $t('client.invoices.lineTax', { rate: item.taxRate, amount: money(item.taxAmount) }) }}
                  </UiText>
                </UiStack>
              </UiStack>
            </UiTableTd>
            <UiTableTd align="right">
              <UiText :as="UiTextTag.Span" size="sm" weight="medium" class="tabular-nums">{{ money(item.amount) }}</UiText>
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>
        <UiTableFoot>
          <UiTableRow :hoverable="false">
            <UiTableTd><UiText :as="UiTextTag.Span" size="sm" tone="muted">{{ $t('client.invoices.subtotal') }}</UiText></UiTableTd>
            <UiTableTd align="right"><UiText :as="UiTextTag.Span" size="sm" class="tabular-nums">{{ money(invoice.subTotal) }}</UiText></UiTableTd>
          </UiTableRow>
          <UiTableRow v-if="invoice.tax > 0" :hoverable="false">
            <UiTableTd><UiText :as="UiTextTag.Span" size="sm" tone="muted">{{ $t('client.invoices.taxWithRate', { rate: invoice.taxRate }) }}</UiText></UiTableTd>
            <UiTableTd align="right"><UiText :as="UiTextTag.Span" size="sm" class="tabular-nums">{{ money(invoice.tax) }}</UiText></UiTableTd>
          </UiTableRow>
          <UiTableRow v-if="invoice.credit > 0" :hoverable="false">
            <UiTableTd><UiText :as="UiTextTag.Span" size="sm" tone="muted">{{ $t('client.invoices.creditApplied') }}</UiText></UiTableTd>
            <UiTableTd align="right"><UiText :as="UiTextTag.Span" size="sm" tone="success" class="tabular-nums">-{{ money(invoice.credit) }}</UiText></UiTableTd>
          </UiTableRow>
          <UiTableRow :hoverable="false" class="bg-rd-surface-2">
            <UiTableTd><UiText :as="UiTextTag.Span" weight="bold">{{ $t('client.invoices.total') }}</UiText></UiTableTd>
            <UiTableTd align="right"><UiText :as="UiTextTag.Span" weight="bold" class="font-display text-lg tabular-nums">{{ money(invoice.total) }}</UiText></UiTableTd>
          </UiTableRow>
        </UiTableFoot>
      </UiTable>

      <UiAlert v-if="invoice.reverseCharge" variant="info" data-testid="invoice-reverse-charge">
        {{ $t('client.invoices.reverseCharge', { vatNumber: invoice.clientVatNumber ?? '' }) }}
      </UiAlert>

      <!-- Who pays the order behind the invoice. -->
      <ClientInvoicesPayerCard :key="invoice.id" :invoice-id="String(invoice.id)" />

      <!-- The reminder to pay: the brand-edged card with the one button that settles it. -->
      <UiAttentionCard
        v-if="isOutstanding"
        :title="$t('client.invoices.unpaidBanner')"
        :icon="CreditCard"
        :tone="isOverdue ? UiTone.Danger : UiTone.Primary"
        testid="invoice-unpaid-banner"
      >
        <template #action>
          <UiButton variant="primary" :to="payPath" size="sm" class="shadow-glow-primary" data-testid="invoice-pay-amount">
            <CreditCard :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('client.invoices.pay') }} {{ money(balanceDue(invoice)) }}
          </UiButton>
        </template>
      </UiAttentionCard>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * One invoice: a glowing hero with the number, the status, the PDF download and print buttons, a pay button while money is
 * owed and the headline figures (amount due, due date, paid at, payment method), then the line items with totals, and a
 * reminder card with the amount to pay. The invoice is read through the invoice payment store.
 */
import { CLIENT_INVOICES_PATH, clientInvoicePayPath } from '~/constants/clientRoutes'
import { AlertCircle, ArrowLeft, CreditCard, Download, FileText, Printer, Wallet } from 'lucide-vue-next'
import { riseClass } from '~/utils/ui/rowMotion'
import ClientInvoicesPayerCard from '~/components/client/invoices/PayerCard.vue'
import { useInvoicePaymentStore } from '~/stores/invoicepayment'
import { usePaymentMethodNamesStore } from '~/stores/paymentmethodnames'
import { formatCurrency } from '~/utils/formatCurrency'
import { EMPTY_DATE, formatDate, formatDateTime } from '~/utils/formatDate'
import { balanceDue, isInvoiceDownloadable, isInvoiceOutstanding, isInvoiceOverdue } from '~/utils/invoice'
import { UiGridTag, UiTextTag, UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** The current route; its params name the record shown. */
const route = useRoute()
/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

// The invoice is read through the invoice store; the key follows the route, so a new invoice is read.
/** The invoice payment store that owns the invoice being read. */
const paymentStore = useInvoicePaymentStore()

usePortalTitle('client.invoices.title', () => (route.params.id ? `#${String(route.params.id)}` : ''))

/** Names the stored payment method the way the admin panel and the invoice PDF do. */
const paymentMethodNames = usePaymentMethodNamesStore()

// The names are read once the page is up; until then a gateway shows its stored id.
onMounted(() => paymentMethodNames.load())
/** Loading flag of the data this page reads. */
const { pending } = await useAsyncData(
  () => `client-invoice-${String(route.params.id)}`,
  async () => {
    const loaded = await paymentStore.loadInvoice(String(route.params.id))
    await paymentStore.loadBankTransfer(String(route.params.id))
    return loaded
  }
)

/** The invoice being read; null until loaded or after a failed read. */
const invoice = computed(() => paymentStore.invoice)

/**
 * Reads the invoice again after credit was applied to it: its credit, total, amount due and status have changed.
 *
 * @returns Resolves once the invoice has been read.
 */
const reload = async (): Promise<void> => {
  await paymentStore.loadInvoice(String(route.params.id))
}

/** The refunds of this invoice the gateway has not paid out yet. */
const pendingRefunds = computed(() => invoice.value?.pendingRefunds ?? [])

/** The sentence for a failed read. */
const error = computed(() => paymentStore.invoiceError)

/** The payment page of this invoice. */
const payPath = computed(() => localePath(clientInvoicePayPath(String(route.params.id))))

/** True once the invoice has loaded and is published; a draft is not the client's to download yet. */
const canDownload = computed(() => invoice.value !== null && isInvoiceDownloadable(invoice.value))

/**
 * Formats one amount on this invoice in the invoice's own billing currency.
 *
 * An invoice's currency is fixed at creation (`MyInvoiceDto.Currency`) and is not always the
 * account's current one, so it is the authority. When it is absent (an invoice predating the
 * field) `formatCurrency` still shows a grouped number with no symbol rather than guessing.
 *
 * @param amount - The amount the API sent for this line.
 * @returns The formatted amount, or an em dash when the line carries no figure.
 */
const money = (amount: string | number | null | undefined): string =>
  formatCurrency(amount, { code: invoice.value?.currency })

/** Whether this invoice still has money owing: one definition, in `utils/invoice.ts`. */
const isOutstanding = computed(() => invoice.value !== null && isInvoiceOutstanding(invoice.value))

/** Whether the due date should be shown in red: one definition, in `utils/invoice.ts`. */
const isOverdue = computed(() => isInvoiceOverdue(invoice.value))
</script>
