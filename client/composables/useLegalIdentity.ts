/**
 * The operator's legal identity and the card schemes they accept, as the storefront shows them in the
 * footer and at checkout. Every value comes from the operator's settings (or their runtime-config
 * fallback), never from a literal in the code, so each install shows its own company.
 *
 * @module composables/useLegalIdentity
 */

import { PortalSettingKey } from '~/constants/portalSettingKey'
import { PAYMENT_CARD_MARKS, type PaymentCardMark } from '~/constants/paymentCardMarks'
import { computed } from 'vue'
import { useLocalizedSetting } from '~/composables/useLocalizedSetting'
import { usePortalSettings } from '~/composables/usePortalSettings'
import { useSiteIdentity } from '~/composables/useSiteIdentity'

/**
 * Parses the operator's accepted card schemes.
 *
 * @param raw - The setting value: comma-separated mark names.
 * @returns The known marks in the operator's order, each once; unknown names are dropped.
 */
export const parseCardMarks = (raw: string): PaymentCardMark[] => {
  const known = new Set<string>(PAYMENT_CARD_MARKS)
  const marks: PaymentCardMark[] = []
  for (const name of raw.split(',').map(part => part.trim().toLowerCase())) {
    if (known.has(name) && !marks.includes(name as PaymentCardMark)) {
      marks.push(name as PaymentCardMark)
    }
  }
  return marks
}

/**
 * Reads the operator's legal name, tax identifier, registered address and accepted card schemes.
 *
 * @returns Reactive `legalName` (the registered name, else the site name; never empty), `taxId` and
 * `address` (empty when unset), the name and the address in the visitor's language when one is set, and `cardMarks` (empty when none is set).
 */
export const useLegalIdentity = () => {
  const { get } = usePortalSettings()
  const { getLocalized } = useLocalizedSetting()
  const { name: siteName } = useSiteIdentity()

  /** The contracting party's name: the registered company name, else the site name. */
  const legalName = computed(() => getLocalized({ key: PortalSettingKey.LegalCompanyName, envKey: 'portalLegalCompanyName' }) || siteName.value)

  /** The company's tax identifier; empty hides it. */
  const taxId = computed(() => get(PortalSettingKey.LegalTaxId, 'portalLegalTaxId'))

  /** The company's registered address; empty hides it. */
  const address = computed(() => getLocalized({ key: PortalSettingKey.LegalAddress, envKey: 'portalLegalAddress' }))

  /** The card schemes the operator accepts, in their order. */
  const cardMarks = computed(() => parseCardMarks(get(PortalSettingKey.PaymentCardMarks, 'portalPaymentCardMarks')))

  return { legalName, taxId, address, cardMarks }
}
