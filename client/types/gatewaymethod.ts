/** One payment gateway an order or invoice may be paid through. */
export interface GatewayMethod {
  /** Gateway module name, what the API expects back. */
  module: string
  /** Gateway name as configured for display. */
  displayName: string
  /** Whether the gateway can keep the payment method entered in a payment for later automatic charges. */
  supportsStoredCredentials: boolean
  /**
   * Set when the gateway cannot charge the payer's currency and charges another one the panel offers,
   * converted at the panel's rate; absent or null when it charges the payer's own currency.
   */
  conversion?: PaymentConversion | null
}

/** The currency a gateway charges instead of the payer's, and the panel's current rate. */
export interface PaymentConversion {
  /** ISO 4217 alpha code of the charge currency. */
  currency: string
  /** Charge-currency units per payer-currency unit; the payment locks the rate of the moment it starts. */
  rate: number
  /** Decimal places the charge currency is shown with. */
  decimals: number
}
