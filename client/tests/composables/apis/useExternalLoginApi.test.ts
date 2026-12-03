/**
 * Tests for `composables/apis/useExternalLoginApi.ts`.
 *
 * Each endpoint function is called for real through `apiFetch` against a stub server, and the
 * test asserts on the path, verb and body that arrived.
 *
 * @module tests/composables/apis/useExternalLoginApi.test
 */

import { afterEach, describe, expect, it } from 'vitest'
import { expectLastRequest, startTransport } from '../../helpers/stubTransport'
import type { ExpectedRequest } from '../../helpers/stubTransport'
import type { StubServer } from '../../helpers/stubServer'
import { useExternalLoginApi } from '~/composables/apis/useExternalLoginApi'
import { HttpMethod } from '~/types/httpmethod'

/** The stub started by the current test. */
let stub: StubServer | undefined

afterEach(async () => {
  await stub?.close()
  stub = undefined
})

/** The api surface under test. */
const api = useExternalLoginApi()

/** Every endpoint function with the request it must send. */
const rows: ExpectedRequest[] = [
  {
    name: 'fetchProviders reads the offered providers',
    call: () => api.fetchProviders(),
    method: HttpMethod.Get,
    url: '/api/portal/auth/external/providers'
  },
  {
    name: 'start posts the return path to the provider',
    call: () => api.start('acme', '/client/dashboard'),
    method: HttpMethod.Post,
    url: '/api/portal/auth/external/acme/start',
    body: { returnPath: '/client/dashboard' }
  },
  {
    name: 'link posts the return path to the provider',
    call: () => api.link('acme', '/client/account'),
    method: HttpMethod.Post,
    url: '/api/portal/auth/external/acme/link',
    body: { returnPath: '/client/account' }
  },
  {
    name: 'fetchLogins reads the linked logins',
    call: () => api.fetchLogins(),
    method: HttpMethod.Get,
    url: '/api/portal/auth/external-logins'
  },
  {
    name: 'unlink deletes by provider key',
    call: () => api.unlink('acme'),
    method: HttpMethod.Delete,
    url: '/api/portal/auth/external-logins/acme'
  }
]

describe('useExternalLoginApi', () => {
  it.each(rows)('$name', async (row) => {
    stub = await startTransport()

    await row.call()

    expectLastRequest(stub, row)
  })

  it('answers an empty list when the providers answer is not a list', async () => {
    stub = await startTransport(() => ({ body: {} }))

    expect(await api.fetchProviders()).toEqual([])
  })

  it('returns the address the start call answers with', async () => {
    stub = await startTransport(() => ({ body: { authorizationUrl: 'https://idp.example/authorize' } }))

    expect(await api.start('acme', null)).toEqual({ authorizationUrl: 'https://idp.example/authorize' })
  })
})
