/**
 * The amount a payment method charges when it cannot charge the payer's currency.
 *
 * The API marks such a method with a `conversion` (the charge currency and the panel's rate). The
 * server converts and rounds the same way when the payment starts, rounding up to the charge
 * currency's minor unit so the charge always covers the amount owed, and locks the rate of that
 * moment; the figure shown here is the estimate at today's rate.
 *
 * @module utils/convertedCharge
 */

import type { PaymentConversion } from '~/types/gatewaymethod'

/**
 * Converts an amount in the payer's currency into the charge currency, rounded up to the
 * charge currency's shown decimals.
 *
 * @param amount - The amount in the payer's currency.
 * @param conversion - The method's conversion.
 * @returns The amount the gateway is expected to charge, or `null` for an amount that is not a finite positive number.
 */
export const convertedChargeAmount = (amount: number | null | undefined, conversion: PaymentConversion): number | null => {
  if (amount === null || amount === undefined || !Number.isFinite(amount) || amount <= 0) {
    return null
  }

  const scale = 10 ** conversion.decimals

  // Rounded on the integer scale with a guard against floating-point noise (2.99 * 390 = 1166.1000000000001).
  const scaled = Number((amount * conversion.rate * scale).toFixed(6))
  return Math.ceil(scaled) / scale
}
