/**
 * Card scheme marks the storefront can show, by the name an operator lists in `portal.payments.card_marks`.
 * Each is served from `/img/payments/<name>.svg`: visa, mastercard and arca ship with the storefront, the operator places the others'
 * official artwork there (schemes publish it in their brand centres), and a mark whose file is absent is not shown.
 *
 * @module constants/paymentCardMarks
 */

/** Every mark name the storefront knows, in a stable order. */
export const PAYMENT_CARD_MARKS = ['visa', 'mastercard', 'amex', 'discover', 'jcb', 'unionpay', 'mir', 'arca'] as const

/** One known card scheme mark. */
export type PaymentCardMark = (typeof PAYMENT_CARD_MARKS)[number]

/** Display name of each mark, used as the image's alternative text. */
export const PAYMENT_CARD_MARK_LABELS: Record<PaymentCardMark, string> = {
  visa: 'Visa',
  mastercard: 'Mastercard',
  amex: 'American Express',
  discover: 'Discover',
  jcb: 'JCB',
  unionpay: 'UnionPay',
  mir: 'Mir',
  arca: 'ArCa',
}

/** Public path of a mark's image. */
export const paymentCardMarkSrc = (mark: PaymentCardMark): string => `/img/payments/${mark}.svg`
