<script setup lang="ts">
/**
 * The two read-only ledgers every invoice tab ends with: the payments received against the
 * invoice, and the full history of payments, refunds and credits.
 */
import { computed, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableHead from '@/components/ui/UiTableHead.vue'
import UiTableHeader from '@/components/ui/UiTableHeader.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import { UiColumnSize, UiCardRole } from '@/utils/ui/table'
import UiText from '@/components/ui/UiText.vue'
import { TRANSACTION_TYPE_OPTIONS } from '@/lib/constants'
import { transactionTypeTone, statusLabel } from '@/lib/tones'
import { usePluginsStore } from '@/stores/plugins'
import { formatDate, EMPTY_VALUE } from '@/lib/format'
import { formatPlainAmount } from '@/lib/money'
import { InvoiceTransactionType } from '@/types/invoice'
import type { InvoiceDetail, InvoiceTransaction } from '@/types/invoice'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiHeadingVariant, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Names a stored payment method: a built-in one translated, a gateway plugin's id by the plugin's name. */
const { paymentMethodLabel, loadPaymentMethodNames } = usePluginsStore()

// The plugin names are read once the screen is up; until then a gateway shows its stored id.
onMounted(loadPaymentMethodNames)

const { t } = useI18n()

const props = defineProps<{
  /** The invoice whose transactions are listed. */
  invoice: InvoiceDetail
}>()

/** Every transaction of the invoice. */
const allTransactions = computed<InvoiceTransaction[]>(() => props.invoice.transactions)

/** Only the payments, for the "Transactions" ledger. */
const payments = computed<InvoiceTransaction[]>(() =>
  allTransactions.value.filter((transaction) => transaction.type === InvoiceTransactionType.Payment),
)

/**
 * Identifies a payment by its gateway and its reference there; the two parts are joined by a character neither can contain.
 *
 * @param transaction - The payment, or the reversal that names it.
 * @returns The key a reversal and the payment it reverses share.
 */
const paymentKey = (transaction: InvoiceTransaction): string => `${transaction.gateway}\u0000${transaction.transactionId}`

/**
 * The payments the gateway took back: a reversal row carries the gateway and the reference of the payment it reverses,
 * so a payment is marked when a reversal with the same gateway and reference exists.
 */
const reversedPaymentKeys = computed<Set<string>>(
  () =>
    new Set(
      allTransactions.value
        .filter((transaction) => transaction.type === InvoiceTransactionType.Reversal && transaction.transactionId)
        .map(paymentKey),
    ),
)

/**
 * Whether a payment was reversed by its gateway afterwards.
 *
 * @param payment - The payment.
 * @returns True when a reversal of it exists.
 */
const isReversed = (payment: InvoiceTransaction): boolean =>
  !!payment.transactionId && reversedPaymentKeys.value.has(paymentKey(payment))

</script>

<template>
  <UiStack data-testid="billing-invoice-transactions">
    <UiDataTable
      :empty-text="t('shared.noRecordsFound')"
      :density="UiTableDensity.Compact"
      :empty="payments.length === 0"
      data-testid="billing-invoice-payments-table"
    >
      <template #header>
        <UiHeading :level="3" :variant="UiHeadingVariant.Card">{{ t('shared.transactions') }}</UiHeading>
      </template>
      <UiTableHead>
        <UiTableRow>
          <UiTableHeader :size="UiColumnSize.Compact">{{ t('shared.date') }}</UiTableHeader>
          <UiTableHeader :size="UiColumnSize.Grow">{{ t('shared.paymentMethod') }}</UiTableHeader>
          <UiTableHeader>{{ t('shared.transactionId') }}</UiTableHeader>
          <UiTableHeader :size="UiColumnSize.Compact" numeric>{{ t('shared.amount') }}</UiTableHeader>
          <UiTableHeader :size="UiColumnSize.Compact" numeric>{{ t('shared.transactionFees') }}</UiTableHeader>
        </UiTableRow>
      </UiTableHead>
      <UiTableBody>
        <UiTableRow v-for="transaction in payments" :key="transaction.id" hoverable>
          <UiTableCell muted>{{ formatDate(transaction.date) }}</UiTableCell>
          <UiTableCell>{{ paymentMethodLabel(transaction.gateway) }}</UiTableCell>
          <UiTableCell muted>{{ transaction.transactionId || EMPTY_VALUE }}</UiTableCell>
          <UiTableCell numeric>
            <UiText :tone="isReversed(transaction) ? UiTextTone.Muted : UiTextTone.Success">{{
              formatPlainAmount(transaction.amount, invoice.currency)
            }}</UiText>
            <UiBadge
              v-if="isReversed(transaction)"
              :tone="UiTone.Danger"
              data-testid="billing-invoice-payment-reversed"
            >{{ t('billing.invoiceTransactions.reversed') }}</UiBadge>
          </UiTableCell>
          <UiTableCell numeric muted>{{ formatPlainAmount(transaction.fees, invoice.currency) }}</UiTableCell>
        </UiTableRow>
      </UiTableBody>
    </UiDataTable>

    <UiDataTable
      :empty-text="t('shared.noRecordsFound')"
      :density="UiTableDensity.Compact"
      :empty="allTransactions.length === 0"
      data-testid="billing-invoice-history-table"
    >
      <template #header>
        <UiHeading :level="3" :variant="UiHeadingVariant.Card">{{ t('shared.transactionHistory') }}</UiHeading>
      </template>
      <UiTableHead>
        <UiTableRow>
          <UiTableHeader :size="UiColumnSize.Compact">{{ t('shared.date') }}</UiTableHeader>
          <UiTableHeader>{{ t('shared.paymentMethod') }}</UiTableHeader>
          <UiTableHeader>{{ t('shared.transactionId') }}</UiTableHeader>
          <UiTableHeader :size="UiColumnSize.Compact" :card-role="UiCardRole.Badge">{{ t('shared.status') }}</UiTableHeader>
          <UiTableHeader :size="UiColumnSize.Grow">{{ t('shared.description') }}</UiTableHeader>
        </UiTableRow>
      </UiTableHead>
      <UiTableBody>
        <UiTableRow v-for="transaction in allTransactions" :key="transaction.id" hoverable>
          <UiTableCell muted>{{ formatDate(transaction.date) }}</UiTableCell>
          <UiTableCell>{{ paymentMethodLabel(transaction.gateway) }}</UiTableCell>
          <UiTableCell muted>{{ transaction.transactionId || EMPTY_VALUE }}</UiTableCell>
          <UiTableCell>
            <UiBadge :tone="transactionTypeTone(transaction.type)">{{ statusLabel(TRANSACTION_TYPE_OPTIONS, transaction.type) }}</UiBadge>
          </UiTableCell>
          <UiTableCell muted>
            <UiText :tone="UiTextTone.Muted" class="whitespace-normal break-words">{{ transaction.notes || EMPTY_VALUE }}</UiText>
          </UiTableCell>
        </UiTableRow>
      </UiTableBody>
    </UiDataTable>
  </UiStack>
</template>
