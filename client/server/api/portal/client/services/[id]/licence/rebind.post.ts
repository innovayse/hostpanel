/**
 * POST /api/portal/client/services/:id/licence/rebind
 * Binds the service's licence to another IP address or host name and answers the licence as it is after the change.
 * Only `binding` is forwarded, and a body whose `binding` is not a string is refused here with 400 `BAD_BODY`; the
 * backend validates the address itself and answers its own refusal in the reader's language.
 *
 * Body: { binding: string }
 *
 * @module server/api/portal/client/services/[id]/licence/rebind.post
 */

import { HttpMethod } from '~/types/httpmethod'
import { BAD_BODY, readBodyObject } from '~/server/utils/readBodyObject'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const { binding } = await readBodyObject(event)

  if (typeof binding !== 'string') {
    throw createError({ statusCode: 400, data: { code: BAD_BODY } })
  }

  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/licence/rebind`, {
    method: HttpMethod.Post,
    body: { binding },
  })
})
