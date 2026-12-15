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

/** How a mark is drawn on a dark page. */
export enum PaymentCardMarkOnDark {
  /** The same image reads on both themes. */
  Same = 'same',
  /** A second image, `<name>-dark.svg`, ships for dark pages. */
  OwnImage = 'ownImage',
  /** The image is made for a light ground, so it keeps one. */
  LightGround = 'lightGround',
}

/** The shipped marks that read on a dark page; any other image is the operator's own and is not known to. */
const MARKS_ON_DARK: Partial<Record<PaymentCardMark, PaymentCardMarkOnDark>> = {
  visa: PaymentCardMarkOnDark.OwnImage,
  mastercard: PaymentCardMarkOnDark.Same,
  arca: PaymentCardMarkOnDark.OwnImage,
}

/** How a mark is drawn on a dark page. */
export const paymentCardMarkOnDark = (mark: PaymentCardMark): PaymentCardMarkOnDark =>
  MARKS_ON_DARK[mark] ?? PaymentCardMarkOnDark.LightGround

/** Public path of the image of a mark that has its own for dark pages. */
export const paymentCardMarkDarkSrc = (mark: PaymentCardMark): string => `/img/payments/${mark}-dark.svg`
