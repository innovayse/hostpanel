<template>
  <UiCard tone="bare" padding="none" class="rd-card rd-gradient-border rd-rise overflow-hidden shadow-[var(--rd-shadow-3)] lg:sticky lg:top-24" data-testid="pay-summary">
    <UiBlock class="border-b border-[var(--rd-line)] px-4 py-4 sm:px-6 sm:py-5">
      <UiHeading :level="2" size="subsection" class="font-display tracking-tight">{{ $t('invoicePay.invoiceNum', { id: invoice.id }) }}</UiHeading>
    </UiBlock>

    <UiStack gap="sm" class="px-4 pt-4 sm:px-6 sm:pt-5">
      <UiStack direction="row" justify="between">
        <UiHeading :level="3" size="bare" class="rd-eyebrow">{{ $t('client.invoices.colDescription') }}</UiHeading>
        <UiHeading :level="3" size="bare" class="rd-eyebrow">{{ $t('client.invoices.colAmount') }}</UiHeading>
      </UiStack>
      <UiKeyValue v-for="item in invoice.items" :key="item.id" :label="item.description" :value="money(item.amount)" />
    </UiStack>

    <UiStack gap="sm" class="mx-6 mt-4 border-t border-[var(--rd-line)] pt-4">
      <UiKeyValue :label="$t('client.invoices.subtotal')" :value="money(invoice.subTotal)" />
      <UiKeyValue v-if="Number(invoice.credit) > 0" :label="$t('client.invoices.creditApplied')" :value="money(invoice.credit)" />
      <UiKeyValue :label="$t('client.invoices.total')" :value="money(invoice.total)" strong />
      <UiKeyValue :label="$t('invoicePay.paymentsToDate')" :value="money(received)" />
    </UiStack>

    <UiBlock class="mt-5 bg-[var(--rd-surface-2)] px-4 py-4 sm:px-6 sm:py-5" data-testid="pay-balance-due">
      <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('invoicePay.balanceDue') }}</UiText>
      <UiBlock as="span" class="mt-1 block font-display text-xl sm:text-3xl font-bold tabular-nums tracking-tight rd-grad-text">{{ money(outstanding) }}</UiBlock>
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PaySummary. The invoice recap beside the payment form: line items, totals, what has been
 * received and, at the foot, the balance still due as the card's headline figure. Every figure
 * is formatted in the invoice's own currency.
 */
import { computed } from 'vue'
import type { ClientInvoice } from '~/types/clientinvoice'
import { formatCurrency } from '~/utils/formatCurrency'
import { balanceDue, paymentsToDate } from '~/utils/invoice'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of PaySummary. */
interface Props {
  /** The invoice being paid. */
  invoice: ClientInvoice
}

/** The props of the component. */
const props = defineProps<Props>()

/** How much has actually been received against this invoice: see `utils/invoice.ts`. */
const received = computed(() => paymentsToDate(props.invoice.transactions))

/** What is still owed: the total less everything received. */
const outstanding = computed(() => balanceDue(props.invoice))

/**
 * Formats one amount in the invoice's own billing currency.
 *
 * An invoice's currency is fixed at creation (`MyInvoiceDto.Currency`), not the account's current
 * one, so it is the authority.
 *
 * @param amount - The amount to format.
 * @returns The formatted amount, or an em dash when there is no figure.
 */
const money = (amount: string | number | null | undefined): string => formatCurrency(amount, { code: props.invoice.currency })
</script>
