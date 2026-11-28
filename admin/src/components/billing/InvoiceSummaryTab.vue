<script setup lang="ts">
/**
 * Summary tab of the invoice screen: who is billed, the dates and amounts, the status, and the
 * actions that move the invoice along (publish, cancel, mark paid). Cancel and mark paid are
 * confirmed first; the outcome of each action (success, or the API's sentence) shows next to the
 * buttons, and below them sit the line items and the transaction ledgers, which only this tab shows.
 */
import { computed, ref, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import InvoiceFactTiles from '@/components/billing/InvoiceFactTiles.vue'
import InvoiceItemsSection from '@/components/billing/InvoiceItemsSection.vue'
import InvoiceTransactionsSection from '@/components/billing/InvoiceTransactionsSection.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { INVOICE_STATUS_OPTIONS } from '@/lib/constants'
import { invoiceStatusTone, statusLabel } from '@/lib/tones'
import { usePluginsStore } from '@/stores/plugins'
import { formatPlainAmount } from '@/lib/money'
import { useBillingStore } from '@/stores/billing'
import { InvoiceBulkAction, InvoiceStatus } from '@/types/invoice'
import type { InvoiceDetail } from '@/types/invoice'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiCardPadding } from '@/utils/ui/card'
import { UiAlignItems, UiDirection, UiGap, UiJustify } from '@/utils/ui/layout'
import { UiHeadingVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { ClientSection, clientSectionPath } from '@/lib/routes'
import { UiActionKind } from '@/utils/ui/actions'

/** Names a stored payment method: a built-in one translated, a gateway plugin's id by the plugin's name. */
const { paymentMethodLabel, ensureLoaded: loadPaymentMethodNames } = usePluginsStore()

// The plugin names are read once the screen is up; until then a gateway shows its stored id.
onMounted(loadPaymentMethodNames)

const { t } = useI18n()

const props = defineProps<{
  /** The invoice to display. */
  invoice: InvoiceDetail
  /** True to hide the editing controls and the action buttons. */
  readonly?: boolean
}>()

/** The actions this tab can run; one runs at a time. */
const SummaryAction = {
  Publish: 'publish',
  Cancel: 'cancel',
  MarkPaid: 'markPaid',
} as const

/** One of the {@link SummaryAction} values. */
type SummaryAction = (typeof SummaryAction)[keyof typeof SummaryAction]

const store = useBillingStore()

/** The action currently in flight, null when idle. */
const running = ref<SummaryAction | null>(null)

/** The action waiting for the operator's confirmation, null when no prompt is open. */
const pending = ref<SummaryAction | null>(null)

/** The outcome line of the last action, shown next to the buttons. */
const feedback = useOutcomeToast()

/** The success sentence of each action. */
const SUCCESS_KEYS: Record<SummaryAction, string> = {
  publish: 'billing.invoiceSummaryTab.published',
  cancel: 'billing.invoiceSummaryTab.cancelled',
  markPaid: 'billing.invoiceSummaryTab.markedPaid',
}

/** Statuses from which the invoice can still be paid. */
const PAYABLE: string[] = [InvoiceStatus.Unpaid, InvoiceStatus.Overdue]

/** Statuses from which the invoice can still be cancelled. */
const CANCELLABLE: string[] = [InvoiceStatus.Draft, InvoiceStatus.Unpaid, InvoiceStatus.Overdue]

/** True when the invoice is a draft the client cannot see yet. */
const isDraft = computed<boolean>(() => props.invoice.status === InvoiceStatus.Draft)

/** True when the invoice can still be paid. */
const canPay = computed<boolean>(() => PAYABLE.includes(props.invoice.status))

/** True when the invoice can still be cancelled. */
const canCancel = computed<boolean>(() => CANCELLABLE.includes(props.invoice.status))

/** True when the confirmation prompt for cancelling is open. */
const confirmingCancel = computed<boolean>(() => pending.value === SummaryAction.Cancel)

/** True when the confirmation prompt for marking paid is open. */
const confirmingMarkPaid = computed<boolean>(() => pending.value === SummaryAction.MarkPaid)

/**
 * Runs one invoice action and shows its outcome next to the buttons: the success sentence, or
 * the API's own sentence when refused. The store has reloaded the invoice on success.
 *
 * @param action - Which action is running.
 * @param task - The store call, given the invoice; true when the change was accepted.
 */
const run = async (action: SummaryAction, task: (invoice: InvoiceDetail) => Promise<boolean>): Promise<void> => {
  running.value = action
  const ok = await task(props.invoice)
  running.value = null
  pending.value = null
  if (ok) {
    feedback.show(t(SUCCESS_KEYS[action]), false)
  } else {
    feedback.show(store.error ?? t('errors.noAnswer'), true)
  }
}

/**
 * Opens the confirmation prompt of an action.
 *
 * @param action - The action to confirm.
 */
const ask = (action: SummaryAction): void => {
  pending.value = action
}

/** Closes the confirmation prompt without running anything; ignored while the action runs. */
const dismiss = (): void => {
  if (running.value === null) {
    pending.value = null
  }
}

/**
 * Publishes the draft.
 *
 * @returns Resolves when the request has settled.
 */
const publish = (): Promise<void> => run(SummaryAction.Publish, (invoice) => store.publishInvoice(invoice.id))

/**
 * Cancels the invoice (after the operator confirmed).
 *
 * @returns Resolves when the request has settled.
 */
const cancel = (): Promise<void> => run(SummaryAction.Cancel, (invoice) => store.cancelInvoice(invoice.id))

/**
 * Marks the invoice paid by hand and reloads it (after the operator confirmed).
 *
 * @returns Resolves when the request has settled.
 */
const markPaid = (): Promise<void> =>
  run(SummaryAction.MarkPaid, async (invoice) => {
    const ok = await store.bulkAction([invoice.id], InvoiceBulkAction.MarkPaid)
    if (ok) {
      await store.fetchById(invoice.id)
    }
    return ok
  })
</script>

<template>
  <UiStack data-testid="billing-invoice-summary">
    <UiAlert v-if="isDraft && !readonly" :variant="UiTone.Info" data-testid="billing-invoice-draft-notice">
      {{ t('billing.invoiceSummaryTab.thisIsADraftInvoice') }}
    </UiAlert>

    <InvoiceFactTiles :invoice="invoice" />

    <UiCard :padding="UiCardPadding.Md" data-testid="billing-invoice-document">
      <UiStack :gap="UiGap.Lg">
        <UiStack :direction="UiDirection.Row" :gap="UiGap.Md" :justify="UiJustify.Between" :align="UiAlignItems.Start" wrap>
          <UiStack :gap="UiGap.Xs">
            <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('shared.clientName') }}</UiText>
            <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" :align="UiAlignItems.Center" wrap>
              <UiHeading :level="2" :variant="UiHeadingVariant.Card" data-testid="billing-invoice-client-name">{{ invoice.clientName }}</UiHeading>
              <UiLink
                :variant="UiButtonVariant.Link"
                :to="clientSectionPath(invoice.clientId, ClientSection.Invoices)"
                data-testid="billing-invoice-client-invoices"
              >
                {{ t('billing.invoiceSummaryTab.viewInvoices') }}
              </UiLink>
            </UiStack>
          </UiStack>
          <UiStack :gap="UiGap.Xs" :align="UiAlignItems.End">
            <UiBadge :tone="invoiceStatusTone(invoice.status)" data-testid="billing-invoice-status">
              {{ statusLabel(INVOICE_STATUS_OPTIONS, invoice.status) }}
            </UiBadge>
            <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
              {{ t('billing.invoiceSummaryTab.paymentMethod') }} {{ invoice.payment.method ? paymentMethodLabel(invoice.payment.method) : t('shared.none') }}
            </UiText>
          </UiStack>
        </UiStack>

        <UiStack v-if="!readonly" :direction="UiDirection.Row" :gap="UiGap.Sm" wrap>
          <UiButton :action="UiActionKind.Send"
            v-if="isDraft"
            :variant="UiButtonVariant.Primary"
            :loading="running === SummaryAction.Publish"
            :disabled="running !== null"
            data-testid="billing-invoice-publish"
            @click="publish"
          >
            {{ t('billing.invoiceSummaryTab.publish') }}
          </UiButton>
          <UiButton :action="UiActionKind.Cancel"
            v-if="canCancel"
            :variant="UiButtonVariant.Secondary"
            :loading="running === SummaryAction.Cancel"
            :disabled="running !== null"
            data-testid="billing-invoice-cancel"
            @click="ask(SummaryAction.Cancel)"
          >
            {{ t('billing.actions.markCancelled') }}
          </UiButton>
          <UiButton :action="UiActionKind.Confirm"
            v-if="canPay"
            :variant="UiButtonVariant.Primary"
            :loading="running === SummaryAction.MarkPaid"
            :disabled="running !== null"
            data-testid="billing-invoice-mark-paid"
            @click="ask(SummaryAction.MarkPaid)"
          >
            {{ t('billing.actions.markPaid') }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiCard>

    <UiDialog
      :open="confirmingCancel"
      :variant="UiDialogVariant.Confirm"
      :title="t('billing.invoiceSummaryTab.confirmCancelTitle')"
      :message="t('billing.invoiceSummaryTab.confirmCancelMessage', { id: invoice.id })"
      :confirm-label="t('billing.actions.markCancelled')"
      :loading="running === SummaryAction.Cancel"
      :tone="UiTone.Danger"
      @confirm="cancel"
      @close="dismiss"
    />
    <UiDialog
      :open="confirmingMarkPaid"
      :variant="UiDialogVariant.Confirm"
      :title="t('billing.invoiceSummaryTab.confirmMarkPaidTitle')"
      :message="t('billing.invoiceSummaryTab.confirmMarkPaidMessage', { id: invoice.id, amount: formatPlainAmount(invoice.amountDue, invoice.currency) })"
      :confirm-label="t('billing.actions.markPaid')"
      :loading="running === SummaryAction.MarkPaid"
      :tone="UiTone.Primary"
      @confirm="markPaid"
      @close="dismiss"
    />

    <InvoiceItemsSection :invoice="invoice" :readonly="readonly" />
    <InvoiceTransactionsSection :invoice="invoice" />
  </UiStack>
</template>
