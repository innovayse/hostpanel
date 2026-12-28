/**
 * What a reader has chosen and typed in the payer block.
 *
 * @module types/payerselection
 */

import type { ContactPerson } from '~/types/contactperson'
import type { PayerChoice } from '~/types/payerchoice'

/** What a reader has chosen and typed in the payer block. */
export interface PayerSelection {
  /** Who pays. */
  choice: PayerChoice
  /** Only the account owner's fields edited by hand; the others follow the account. Null while none was. */
  own: Partial<ContactPerson> | null
  /** The other person as typed; null until a field of theirs is edited. */
  other: ContactPerson | null
}
