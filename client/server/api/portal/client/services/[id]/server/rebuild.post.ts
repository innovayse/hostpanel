/**
 * POST /api/portal/client/services/:id/server/rebuild
 * Reinstalls the service's virtual server from an image and answers the new root password. Only
 * `imageId` is forwarded; the image is checked by the backend, which answers its own refusal when it
 * is unknown. The answer holds a secret, so it is marked `no-store` and is never logged here.
 *
 * Body: { imageId: string }
 *
 * @module server/api/portal/client/services/[id]/server/rebuild.post
 */

import { HttpMethod } from '~/types/httpmethod'

/** Body this route accepts. */
interface RebuildBody {
  /** The provider's id of the image to install. */
  imageId?: unknown
}

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const body = await readBody<RebuildBody>(event)

  // No check on the image here: the backend validates it and answers in the reader's language.
  const secret = await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/server/rebuild`, {
    method: HttpMethod.Post,
    body: { imageId: typeof body?.imageId === 'string' ? body.imageId : '' },
  })
  setResponseHeader(event, 'Cache-Control', 'no-store')
  return secret
})
