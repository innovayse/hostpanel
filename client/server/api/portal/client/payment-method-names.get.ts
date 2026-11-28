/**
 * GET /api/portal/client/payment-method-names
 * Lists the readable name of every stored gateway id via the C# backend, so an invoice, a service or a domain
 * names its payment method the same way the admin panel and the invoice PDF do.
 * Requires an authenticated client session.
 *
 * @module server/api/portal/client/payment-method-names.get
 */

import type { PaymentMethodName } from '~/types/paymentmethodname'

export default defineEventHandler(async (event) => {
  return await internalApiCall<PaymentMethodName[]>(event, '/payment-method-names')
})
