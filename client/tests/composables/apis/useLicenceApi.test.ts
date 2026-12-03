/**
 * Tests for `composables/apis/useLicenceApi.ts`.
 *
 * Each endpoint function is called for real through `apiFetch` against a stub server, and the test asserts on the
 * path, verb and body that arrived.
 *
 * @module tests/composables/apis/useLicenceApi.test
 */

import { afterEach, describe, expect, it } from 'vitest'
import { expectLastRequest, startTransport } from '../../helpers/stubTransport'
import type { ExpectedRequest } from '../../helpers/stubTransport'
import type { StubServer } from '../../helpers/stubServer'
import { useLicenceApi } from '~/composables/apis/useLicenceApi'
import { HttpMethod } from '~/types/httpmethod'

/** The stub started by the current test. */
let stub: StubServer | undefined

afterEach(async () => {
  await stub?.close()
  stub = undefined
})

/** The api surface under test. */
const api = useLicenceApi()

/** Every endpoint function with the request it must send. */
const rows: ExpectedRequest[] = [
  { name: 'fetchLicence reads the licence of the service', call: () => api.fetchLicence('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/licence' },
  { name: 'rebindLicence posts the new address', call: () => api.rebindLicence('9', '203.0.113.9'), method: HttpMethod.Post, url: '/api/portal/client/services/9/licence/rebind', body: { binding: '203.0.113.9' } },
]

describe('useLicenceApi', () => {
  it.each(rows)('$name', async (row) => {
    stub = await startTransport()

    await row.call()

    expectLastRequest(stub, row)
  })
})
