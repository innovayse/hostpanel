<script setup lang="ts">
/**
 * Refund tab of the invoice screen: pick a payment, the amount and the kind of refund, decide
 * what happens to the credit the payment created, and send it. A draft, cancelled or already
 * refunded invoice takes no refund, so the form is replaced by the reason. The refund is confirmed
 * first (amount and method in the prompt), and its outcome (success, or the API's sentence) shows
 * in the tab.
 */
import { computed, onMounted, ref, watch } from 'vue'
import { formatPlainAmount } from '@/lib/money'
import { useI18n } from 'vue-i18n'
import InvoicePendingRefunds from '@/components/billing/InvoicePendingRefunds.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiFormActions from '@/components/ui/UiFormActions.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiRadio from '@/components/ui/UiRadio.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { useBillingStore } from '@/stores/billing'
import { usePluginsStore } from '@/stores/plugins'
import { Icon } from '@/lib/icons'
import { InvoiceRefundType, InvoiceTransactionType, InvoiceStatus, PendingGatewayRefundStatus } from '@/types/invoice'
import type { InvoiceDetail, InvoiceTransaction } from '@/types/invoice'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiCardPadding } from '@/utils/ui/card'
import { UiInputType } from '@/utils/ui/input'
import { UiGap } from '@/utils/ui/layout'
import { UiLabelVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import { UiDialogVariant } from '@/utils/ui/dialog'

const { t } = useI18n()

const props = defineProps<{
  /** The invoice to refund a payment of. */
  invoice: InvoiceDetail
  /** True to show the notice without the refund form. */
  readonly?: boolean
}>()

/** What happens to the credit a refunded payment created. */
enum CreditAction {
  None = '',
  Remove = 'remove',
  Leave = 'leave',
}

const store = useBillingStore()

/** Names a stored payment method: a built-in one translated, a gateway plugin's id by the plugin's name. */
const { paymentMethodLabel, loadPaymentMethodNames } = usePluginsStore()

// The plugin names are read once the screen is up; until then a gateway shows its stored id.
onMounted(loadPaymentMethodNames)

/** Id of the payment picked for refund, as the select holds it. */
const selectedTransactionId = ref('')

/** Amount to refund. */
const refundAmount = ref(0)

/** True for a credit top-up invoice, which is refunded by hand only: the refund takes the credit off the balance itself. */
const isTopUp = computed<boolean>(() => props.invoice.isCreditTopUp)

/**
 * Kind of refund the form starts on: the only one a top-up allows, else through the gateway.
 *
 * @returns The refund kind to start on.
 */
const defaultRefundType = (): InvoiceRefundType => (isTopUp.value ? InvoiceRefundType.Manual : InvoiceRefundType.Gateway)

/** Kind of refund. */
const refundType = ref<InvoiceRefundType>(defaultRefundType())

/** Reference of the refund, for a refund made outside the gateway. */
const refundReference = ref('')

/** The choice about the credit; the refund waits for it. */
const creditAction = ref<CreditAction>(CreditAction.None)

/** True while the refund is being sent. */
const processing = ref(false)

/** True while the confirmation prompt of the refund is open. */
const confirming = ref(false)

/** The outcome line of the last refund, shown in the tab. */
const feedback = useOutcomeToast()

/** Payments that can still be refunded. */
const payments = computed<InvoiceTransaction[]>(() =>
  (props.invoice.transactions ?? []).filter((transaction) => transaction.type === InvoiceTransactionType.Payment),
)

/** What the gateway refunds still waiting for their payout hold, so the same money is not proposed twice. */
const reserved = computed<number>(() =>
  (props.invoice.pendingRefunds ?? [])
    .filter((refund) => refund.status === PendingGatewayRefundStatus.Pending)
    .reduce((sum, refund) => sum + refund.amount, 0),
)

/**
 * What can still be refunded: the payments recorded against the invoice less the refunds already
 * made, the payments a gateway took back and what pending gateway refunds hold. The API refuses a larger
 * amount; this only proposes a starting value.
 */
const refundable = computed<number>(() =>
  Math.max(0, (props.invoice.transactions ?? []).reduce((sum, transaction) => {
    if (transaction.type === InvoiceTransactionType.Payment) {
      return sum + transaction.amount
    }
    if (transaction.type === InvoiceTransactionType.Refund || transaction.type === InvoiceTransactionType.Reversal) {
      return sum - Math.abs(transaction.amount)
    }
    return sum
  }, 0) - reserved.value),
)

/** The picked payment, if any. */
const selectedPayment = computed<InvoiceTransaction | undefined>(() =>
  payments.value.find((transaction) => String(transaction.id) === selectedTransactionId.value),
)

/** True when the refund is made outside the gateway and needs a reference. */
const isManual = computed<boolean>(() => refundType.value === InvoiceRefundType.Manual)

/** True when the invoice is a draft, which cannot be refunded. */
const isDraft = computed<boolean>(() => props.invoice.status === InvoiceStatus.Draft)

/** True when the invoice is cancelled, which cannot be refunded. */
const isCancelled = computed<boolean>(() => props.invoice.status === InvoiceStatus.Cancelled)

/** True when the invoice was already refunded. */
const isRefunded = computed<boolean>(() => props.invoice.status === InvoiceStatus.Refunded)

/** True when the refund form is replaced by a notice. */
const formBlocked = computed<boolean>(() => isDraft.value || isCancelled.value || isRefunded.value)

/**
 * True when the refund can be sent: a payment is picked, the amount is above zero and the credit
 * question answered.
 */
const canRefund = computed<boolean>(
  () =>
    selectedTransactionId.value !== ''
    && refundAmount.value > 0
    && (isTopUp.value || creditAction.value !== CreditAction.None)
    && !processing.value,
)

/** Options of the payment select. */
const transactionOptions = computed(() => {
  if (payments.value.length === 0) {
    return [{ value: '', label: t('billing.invoiceRefundTab.noTransactionsAppliedToThis') }]
  }
  return [
    { value: '', label: t('billing.invoiceRefundTab.selectATransaction') },
    ...payments.value.map((transaction) => ({
      value: String(transaction.id),
      label: `#${transaction.id} ${formatPlainAmount(transaction.amount, props.invoice.currency)} (${paymentMethodLabel(transaction.gateway)})`,
    })),
  ]
})

/** Options of the refund-kind select. */
const refundTypeOptions = computed(() => {
  const manual = { value: InvoiceRefundType.Manual, label: t('billing.invoiceRefundTab.manualRefundProcessedExternally') }
  // A top-up is refunded by hand only: a gateway refund or a refund back to the balance would send the same money twice.
  if (isTopUp.value) {
    return [manual]
  }
  return [
    { value: InvoiceRefundType.Gateway, label: t('billing.invoiceRefundTab.refundThroughGateway') },
    manual,
    { value: InvoiceRefundType.CreditBalance, label: t('billing.addTransaction.addToClientSCredit') },
  ]
})

/** The kind of refund actually sent: removing the credit turns it into a credit-balance refund. */
const sentKind = computed<InvoiceRefundType>(() =>
  creditAction.value === CreditAction.Remove ? InvoiceRefundType.CreditBalance : refundType.value,
)

/** The confirmation sentence, naming the amount and the method of the refund. */
const confirmMessage = computed<string>(() =>
  t('billing.invoiceRefundTab.confirmRefundMessage', {
    amount: formatPlainAmount(refundAmount.value, props.invoice.currency),
    method: refundTypeOptions.value.find((option) => option.value === sentKind.value)?.label ?? sentKind.value,
  }),
)

/** The warning that explains what the credit question is about. */
const creditWarning = computed<string>(() => {
  const refunded = formatPlainAmount(selectedPayment.value?.amount, props.invoice.currency)
  const balance = formatPlainAmount(props.invoice.amounts.credit, props.invoice.currency)
  return `${t('billing.invoiceRefundTab.theseTransactionsResultedInA')} ${refunded}${t('billing.invoiceRefundTab.theCurrentCreditBalanceIs')} ${balance}.`
})

/** Picking a payment resets the credit answer and proposes the payment, capped at what is still refundable. */
watch(selectedTransactionId, () => {
  creditAction.value = CreditAction.None
  if (selectedPayment.value !== undefined) {
    refundAmount.value = Math.max(0, Math.min(selectedPayment.value.amount, refundable.value))
  }
})

/** Opens the confirmation prompt when the form is complete. */
const askRefund = (): void => {
  if (canRefund.value) {
    confirming.value = true
  }
}

/** Closes the confirmation prompt; ignored while the refund is being sent. */
const dismiss = (): void => {
  if (!processing.value) {
    confirming.value = false
  }
}

/**
 * Sends the confirmed refund and shows the outcome; on success the form is cleared.
 *
 * @returns Resolves when the request has settled.
 */
const refund = async (): Promise<void> => {
  if (!canRefund.value) {
    return
  }
  processing.value = true
  const kind = sentKind.value
  const manual = kind === InvoiceRefundType.Manual
  const ok = await store.refundPayment(props.invoice.id, {
    amount: refundAmount.value,
    refundType: kind,
    gateway: manual ? selectedPayment.value?.gateway : undefined,
    refundTransactionId: manual ? refundReference.value : undefined,
  })
  processing.value = false
  confirming.value = false
  if (!ok) {
    feedback.show(store.error ?? t('errors.noAnswer'), true)
    return
  }
  selectedTransactionId.value = ''
  refundAmount.value = 0
  refundType.value = defaultRefundType()
  refundReference.value = ''
  creditAction.value = CreditAction.None
  feedback.show(t('billing.invoiceRefundTab.refunded'), false)
}
</script>

<template>
  <UiStack data-testid="billing-invoice-refund">
    <InvoicePendingRefunds :invoice="invoice" :readonly="readonly" />

    <UiAlert v-if="readonly && payments.length === 0" :variant="UiTone.Warning" data-testid="billing-invoice-refund-none">
      {{ t('billing.invoiceRefundTab.thereAreNoTransactionsThat') }}
    </UiAlert>

    <template v-if="!readonly">
      <UiAlert v-if="isDraft" :variant="UiTone.Warning" data-testid="billing-invoice-refund-draft">
        {{ t('billing.invoiceRefundTab.publishTheInvoiceBeforeRequesting') }}
      </UiAlert>
      <UiAlert v-else-if="isCancelled" :variant="UiTone.Warning" data-testid="billing-invoice-refund-cancelled">
        {{ t('billing.invoiceRefundTab.cannotRefundACancelledInvoice') }}
      </UiAlert>
      <UiAlert v-else-if="isRefunded" :variant="UiTone.Warning" data-testid="billing-invoice-refund-refunded">
        {{ t('billing.invoiceRefundTab.thisInvoiceHasAlreadyBeen') }}
      </UiAlert>

      <UiAlert v-if="isTopUp && !formBlocked" :variant="UiTone.Info" data-testid="billing-invoice-refund-top-up">
        {{ t('billing.invoiceRefundTab.topUpRefund') }}
      </UiAlert>

      <UiCard v-if="!formBlocked" :padding="UiCardPadding.Md">
        <UiForm stacked data-testid="billing-invoice-refund-form" @submit="askRefund">
          <UiField :label="t('shared.transactions')">
            <UiSelect
              v-model="selectedTransactionId"
              :options="transactionOptions"
              :placeholder="t('billing.invoiceRefundTab.selectATransaction')"
              data-testid="billing-invoice-refund-transaction"
            />
          </UiField>
          <UiField :label="t('shared.amount')" :error="store.fieldErrors.amount">
            <UiNumberInput v-model="refundAmount" :step="0.01" :min="0" placeholder="0.00" data-testid="billing-invoice-refund-amount" />
          </UiField>
          <UiField :label="t('billing.invoiceRefundTab.refundType')" :error="store.fieldErrors.refundType">
            <UiSelect v-model="refundType" :options="refundTypeOptions" :placeholder="t('billing.invoiceRefundTab.refundType')" />
          </UiField>
          <UiField v-if="isManual" :label="t('shared.transactionId')" :error="store.fieldErrors.refundTransactionId">
            <template #default="{ id, invalid }">
              <UiInput
                :id="id"
                v-model="refundReference"
                :type="UiInputType.Text"
                :invalid="invalid"
                :placeholder="t('billing.invoiceRefundTab.externalRefundReference')"
                data-testid="billing-invoice-refund-reference"
              />
            </template>
          </UiField>

          <UiStack v-if="selectedPayment && !isTopUp" :gap="UiGap.Sm" data-testid="billing-invoice-refund-credit">
            <UiText :tone="UiTextTone.Danger" :size="UiTextSize.Md">{{ t('billing.invoiceRefundTab.warning') }}</UiText>
            <UiText :tone="UiTextTone.Secondary" :size="UiTextSize.Md">{{ creditWarning }}</UiText>
            <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Md">{{ t('billing.invoiceRefundTab.weCanThereforeAutomaticallyRemove') }}</UiText>
            <UiLabel :variant="UiLabelVariant.Inline">
              <UiRadio
                v-model="creditAction"
                :value="CreditAction.Remove"
                data-testid="billing-invoice-refund-credit-remove"
              />
              {{ t('billing.invoiceRefundTab.clickHereToRemoveThe') }}
            </UiLabel>
            <UiLabel :variant="UiLabelVariant.Inline">
              <UiRadio
                v-model="creditAction"
                :value="CreditAction.Leave"
                data-testid="billing-invoice-refund-credit-leave"
              />
              {{ t('billing.invoiceRefundTab.clickHereToLeaveThe') }}
            </UiLabel>
          </UiStack>

          <UiFormActions>
            <UiButton :icon="Icon.Undo"
              :type="UiButtonType.Submit"
              :variant="UiButtonVariant.Primary"
              :loading="processing"
              :disabled="!canRefund"
              data-testid="billing-invoice-refund-submit"
            >
              {{ t('billing.invoiceRefundTab.refund') }}
            </UiButton>
          </UiFormActions>
        </UiForm>
      </UiCard>


      <UiDialog
        :open="confirming"
        :variant="UiDialogVariant.Confirm"
        :title="t('billing.invoiceRefundTab.confirmRefundTitle')"
        :message="confirmMessage"
        :confirm-label="t('billing.invoiceRefundTab.refund')"
        :loading="processing"
        :tone="UiTone.Danger"
        @confirm="refund"
        @close="dismiss"
      />
    </template>
  </UiStack>
</template>
