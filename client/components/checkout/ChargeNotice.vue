<template>
  <!-- What is charged, in which currency and where it is paid, stated before the pay button. -->
  <UiStack gap="sm" class="rounded-xl border border-rd-line bg-rd-surface-2 p-3 text-sm sm:p-4" data-testid="checkout-charge-notice">
    <UiText v-if="charge" size="sm" tone="inherit" class="text-rd-text" data-testid="checkout-charge-line">
      {{ charge }}
    </UiText>
    <UiStack direction="row" wrap align="center" justify="between" gap="sm">
      <UiLink
        :to="`${localePath(SITE_PRIVACY_PATH)}#legal-section-${CARD_DATA_SECTION}`"
        tone="primary"
        :underline="false"
        class="inline-flex min-h-11 items-center text-xs sm:min-h-0"
        testid="checkout-card-data-link"
      >
        {{ $t('checkout.chargeNotice.cardData') }}
      </UiLink>
      <UiPaymentMarks testid="checkout-payment-marks" />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * CheckoutChargeNotice: the disclosure card schemes ask for at the point of payment. It names the amount
 * with its currency code and how the payment is made, before the pay button, without naming the processor:
 * the way to pay follows from the gateway's kind and the cards the operator accepts. It links to the card
 * data section of the privacy policy; and shows the operator's accepted card marks.
 *
 * When the chosen gateway charges another currency than the payer's, the amount and code are the
 * converted ones the gateway is expected to charge, as the gateway option states.
 */
import { computed } from 'vue'
import UiPaymentMarks from '~/components/ui/UiPaymentMarks.vue'
import { SITE_PRIVACY_PATH } from '~/constants/siteRoutes'
import { CARD_DATA_SECTION } from '~/constants/legalAnchors'
import { paymentGatewayKind } from '~/constants/paymentGatewayKind'
import { useLegalIdentity } from '~/composables/useLegalIdentity'
import { useCurrencyStore } from '~/stores/currency'
import type { GatewayMethod } from '~/types/gatewaymethod'
import { PaymentGatewayKind } from '~/types/paymentgatewaykind'
import { convertedChargeAmount } from '~/utils/convertedCharge'
import { formatMoney } from '~/utils/formatMoney'

/** Props of CheckoutChargeNotice. */
interface Props {
  /** The chosen payment method; null before one is chosen. */
  method: GatewayMethod | null
  /** The order total in the payer's currency. */
  amount: number
  /** ISO 4217 code of the payer's currency. */
  currency: string | null
}

/** The props of the component. */
const props = defineProps<Props>()

/** The translator. */
const { t } = useI18n()
/** Prefixes a path with the active locale. */
const localePath = useLocalePath()
/** The configured currencies, for symbols and decimals. */
const currencyStore = useCurrencyStore()
/** The card schemes the operator accepts. */
const { cardMarks } = useLegalIdentity()

/** i18n key of the sentence that says how the chosen method is paid. */
const wayKey = computed(() => {
  if (props.method && paymentGatewayKind(props.method.module) === PaymentGatewayKind.BankTransfer) {
    return 'checkout.chargeNotice.bankTransfer'
  }
  return cardMarks.value.length ? 'checkout.chargeNotice.card' : 'checkout.chargeNotice.online'
})

/**
 * The charge sentence: amount with its currency code and how it is paid. Empty until a method is
 * chosen and the currency is known, since naming a charge before then would be a guess.
 */
const charge = computed(() => {
  if (!props.method || !props.currency) {
    return ''
  }
  const conversion = props.method.conversion
  const converted = conversion ? convertedChargeAmount(props.amount, conversion) : null
  const code = conversion && converted !== null ? conversion.currency : props.currency
  const money = conversion && converted !== null
    ? { ...currencyStore.moneyCurrencyFor(code), decimals: conversion.decimals }
    : currencyStore.moneyCurrencyFor(code)
  const total = t('checkout.chargeNotice.total', { amount: formatMoney(converted ?? props.amount, money) })
  return `${total} ${t(wayKey.value)}`
})
</script>
