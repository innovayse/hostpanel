<script setup lang="ts">
/**
 * Pending gateway refunds of the invoice screen: the refunds the payment plugin accepted but had not
 * paid out when they were started, oldest first. Each row shows the amount, where it stands, when it
 * was started, last checked and resolved, and the link the payee opens to receive it (only an https
 * link is shown, opened in a new tab). A refund still waiting carries a Check now button (hidden while
 * the invoice is read-only) that asks the gateway at once instead of waiting for the scheduled pass;
 * the outcome (success, or the API's own sentence, a rate-limit refusal included) shows in the tab.
 */
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableHead from '@/components/ui/UiTableHead.vue'
import UiTableHeader from '@/components/ui/UiTableHeader.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { EMPTY_VALUE, formatDateTime } from '@/lib/format'
import { Icon } from '@/lib/icons'
import { formatPlainAmount } from '@/lib/money'
import { pendingRefundStatusTone } from '@/lib/tones'
import { useBillingStore } from '@/stores/billing'
import { PendingGatewayRefundStatus } from '@/types/invoice'
import type { InvoiceDetail, PendingGatewayRefund } from '@/types/invoice'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiCardPadding } from '@/utils/ui/card'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiColumnSize, UiCardRole } from '@/utils/ui/table'
import { UiHeadingVariant } from '@/utils/ui/text'

const { t } = useI18n()

/** Props of the list. */
const props = defineProps<{
  /** The invoice whose pending gateway refunds are listed. */
  invoice: InvoiceDetail
  /** True to list the refunds without the Check now buttons (the read-only view of the invoice). */
  readonly?: boolean
}>()

/** The invoices store: owns the check and reloads the invoice after it. */
const store = useBillingStore()

/** The refund being checked, null while no check is running. */
const checkingId = ref<number | null>(null)

/** The outcome line of the last check, shown in the tab. */
const feedback = useOutcomeToast()

/** The refunds of the invoice, as the API sent them. */
const refunds = computed<PendingGatewayRefund[]>(() => props.invoice.pendingRefunds ?? [])

/** Labels of the refund statuses. */
const statusLabels = computed<Record<PendingGatewayRefundStatus, string>>(() => ({
  [PendingGatewayRefundStatus.Pending]: t('billing.invoicePendingRefunds.statusPending'),
  [PendingGatewayRefundStatus.Completed]: t('billing.invoicePendingRefunds.statusCompleted'),
  [PendingGatewayRefundStatus.Failed]: t('billing.invoicePendingRefunds.statusFailed'),
  [PendingGatewayRefundStatus.NeedsAttention]: t('billing.invoicePendingRefunds.statusNeedsAttention'),
}))

/**
 * The claim link of a refund when it may be shown: an https address. Anything else (another scheme, a
 * relative or malformed link) is not rendered as a link, so a stored value can never become a script link.
 *
 * @param refund - The refund.
 * @returns The link, or null when there is none to show.
 */
const claimHref = (refund: PendingGatewayRefund): string | null => {
  if (refund.claimUrl === null) {
    return null
  }
  try {
    return new URL(refund.claimUrl).protocol === 'https:' ? refund.claimUrl : null
  } catch {
    return null
  }
}

/**
 * Asks the gateway about a refund now and shows the outcome; the invoice is reloaded, so the row is the
 * refund as it stands after the check.
 *
 * @param refund - The refund to check.
 * @returns Resolves when the request has settled.
 */
const check = async (refund: PendingGatewayRefund): Promise<void> => {
  if (checkingId.value !== null) {
    return
  }
  checkingId.value = refund.id
  /** The invoice the check was asked for. */
  const invoiceId = props.invoice.id
  /** True when the API answered the check. */
  const ok = await store.checkPendingRefund(invoiceId, refund.id)
  checkingId.value = null
  // The outcome belongs to the invoice it was asked for; another one is open now.
  if (props.invoice.id !== invoiceId) {
    return
  }
  if (!ok) {
    feedback.show(store.error ?? t('errors.noAnswer'), true)
    return
  }
  feedback.show(t('billing.invoicePendingRefunds.checked'), false)
}
</script>

<template>
  <UiCard v-if="refunds.length > 0" :padding="UiCardPadding.Md" data-testid="billing-invoice-pending-refunds">
    <UiStack>
      <UiHeading :level="3" :variant="UiHeadingVariant.Card">{{ t('billing.invoicePendingRefunds.title') }}</UiHeading>
      <UiDataTable :density="UiTableDensity.Compact">
        <UiTableHead>
          <UiTableRow>
            <UiTableHeader :size="UiColumnSize.Compact" numeric>{{ t('shared.amount') }}</UiTableHeader>
            <UiTableHeader :size="UiColumnSize.Compact" :card-role="UiCardRole.Badge">{{ t('shared.status') }}</UiTableHeader>
            <UiTableHeader>{{ t('billing.invoicePendingRefunds.started') }}</UiTableHeader>
            <UiTableHeader>{{ t('billing.invoicePendingRefunds.lastChecked') }}</UiTableHeader>
            <UiTableHeader>{{ t('billing.invoicePendingRefunds.resolved') }}</UiTableHeader>
            <UiTableHeader>{{ t('billing.invoicePendingRefunds.claimLink') }}</UiTableHeader>
            <UiTableHeader actions />
          </UiTableRow>
        </UiTableHead>
        <UiTableBody>
          <UiTableRow v-for="refund in refunds" :key="refund.id" :data-testid="`billing-invoice-pending-refund-${refund.id}`">
            <UiTableCell numeric>{{ formatPlainAmount(refund.amount, refund.currency) }}</UiTableCell>
            <UiTableCell>
              <UiBadge :tone="pendingRefundStatusTone(refund.status)">{{ statusLabels[refund.status] ?? refund.status }}</UiBadge>
              <p
                v-if="refund.status === PendingGatewayRefundStatus.NeedsAttention && refund.attentionReason"
                class="mt-1 text-xs text-text-secondary"
                :data-testid="`billing-invoice-pending-refund-reason-${refund.id}`"
              >{{ refund.attentionReason }}</p>
            </UiTableCell>
            <UiTableCell muted>{{ formatDateTime(refund.createdAt) }}</UiTableCell>
            <UiTableCell muted>{{ formatDateTime(refund.checkedAt) }}</UiTableCell>
            <UiTableCell muted>{{ formatDateTime(refund.resolvedAt) }}</UiTableCell>
            <UiTableCell>
              <a
                v-if="claimHref(refund) !== null"
                :href="claimHref(refund) ?? undefined"
                target="_blank"
                rel="noopener noreferrer"
                class="text-text-accent underline underline-offset-2 hover:text-text-primary"
                :data-testid="`billing-invoice-pending-refund-claim-${refund.id}`"
              >{{ t('billing.invoicePendingRefunds.openClaimLink') }}</a>
              <template v-else>{{ EMPTY_VALUE }}</template>
            </UiTableCell>
            <UiTableCell actions>
              <UiButton
                v-if="!readonly && refund.status === PendingGatewayRefundStatus.Pending"
                :icon="Icon.Refresh"
                :variant="UiButtonVariant.Secondary"
                :loading="checkingId === refund.id"
                :disabled="checkingId !== null"
                :data-testid="`billing-invoice-pending-refund-check-${refund.id}`"
                @click="check(refund)"
              >
                {{ t('billing.invoicePendingRefunds.checkNow') }}
              </UiButton>
            </UiTableCell>
          </UiTableRow>
        </UiTableBody>
      </UiDataTable>
    </UiStack>
  </UiCard>
</template>
