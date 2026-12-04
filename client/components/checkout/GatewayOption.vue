<template>
  <UiOptionCard
    :name="name"
    :value="method.module"
    :model-value="modelValue"
    :label="method.displayName || method.module"
    :description="description"
    :icon="PAYMENT_GATEWAY_KIND_ICON[kind]"
    :disabled="disabled"
    @update:model-value="emit('update:modelValue', String($event))"
  />
</template>

<script setup lang="ts">
/**
 * GatewayOption: one payment gateway as a selectable row of a checkout picker.
 *
 * Picks the icon and the short description ("Pay by card") from the gateway's kind, so every
 * picker that lists gateways shows them the same way.
 * A gateway that charges another currency than the payer's shows the converted amount with its equivalent in
 * the payer's currency when the picker passes the amount. Attributes it does not declare, such as
 * `testid` and the palette classes of a storefront template, go to the {@link UiOptionCard}.
 */
import { computed } from 'vue'
import { PAYMENT_GATEWAY_KIND_DESCRIPTION_KEY, PAYMENT_GATEWAY_KIND_ICON, paymentGatewayKind } from '~/constants/paymentGatewayKind'
import { useCurrencyStore } from '~/stores/currency'
import type { GatewayMethod } from '~/types/gatewaymethod'
import { convertedChargeAmount } from '~/utils/convertedCharge'
import { formatMoney } from '~/utils/formatMoney'

/** Props of GatewayOption. */
interface Props {
  /** The gateway this row stands for. */
  method: GatewayMethod
  /** Group name shared by the rows of one picker. */
  name: string
  /** Module name of the chosen gateway (v-model). */
  modelValue?: string | null
  /** True when the row cannot be chosen, for instance because the person may not place orders. */
  disabled?: boolean
  /** The amount being paid, in the payer's currency; shown converted when the gateway charges another currency. */
  amount?: number | null
  /** ISO 4217 code of the payer's currency, the one {@link Props.amount} is in. */
  currency?: string | null
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), { modelValue: undefined, disabled: false, amount: null, currency: null })

/** Emits the component raises. */
const emit = defineEmits<{
  /** This gateway was chosen. */
  'update:modelValue': [module: string]
}>()

/** The translator. */
const { t } = useI18n()

/** The kind of the gateway: its icon and description follow from it. */
const kind = computed(() => paymentGatewayKind(props.method.module))

/** The configured currencies, for the symbols and decimals of both amounts. */
const currencyStore = useCurrencyStore()

/**
 * For a gateway that charges another currency: the converted amount with its equivalent in the payer's
 * currency, or just the charge currency when the amount is not known.
 */
const conversionNote = computed(() => {
  const conversion = props.method.conversion
  if (!conversion) {
    return undefined
  }

  const charged = convertedChargeAmount(props.amount, conversion)
  if (charged === null) {
    return t('checkout.conversion.chargedIn', { currency: conversion.currency })
  }

  return t('checkout.conversion.charged', {
    charged: formatMoney(charged, { ...currencyStore.moneyCurrencyFor(conversion.currency), decimals: conversion.decimals }),
    original: formatMoney(props.amount, currencyStore.moneyCurrencyFor(props.currency))
  })
})

/** The short description of the kind, followed by the conversion note when the gateway charges another currency. */
const description = computed(() => {
  const key = PAYMENT_GATEWAY_KIND_DESCRIPTION_KEY[kind.value]
  const parts = [key ? t(key) : undefined, conversionNote.value].filter((part): part is string => Boolean(part))
  return parts.length ? parts.join(' · ') : undefined
})
</script>
