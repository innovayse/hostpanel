/**
 * GET /api/portal/client/invoices/:id/payer
 * Returns the order behind the signed-in client's invoice and its payer, from the C# backend.
 * Requires an authenticated client session.
 *
 * @module server/api/portal/client/invoices/[id]/payer.get
 */

import type { InvoicePayer } from '~/types/invoicepayer'

export default defineEventHandler(async (event): Promise<InvoicePayer> => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<InvoicePayer>(event, `/me/invoices/${id}/payer`)
})
