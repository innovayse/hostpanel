/**
 * Tests for `composables/apis/useCertificateApi.ts`.
 *
 * Each endpoint function is called for real through `apiFetch` against a stub server, and the test asserts on the
 * path, verb and body that arrived.
 *
 * @module tests/composables/apis/useCertificateApi.test
 */

import { afterEach, describe, expect, it } from 'vitest'
import { expectLastRequest, startTransport } from '../../helpers/stubTransport'
import type { ExpectedRequest } from '../../helpers/stubTransport'
import type { StubServer } from '../../helpers/stubServer'
import { useCertificateApi } from '~/composables/apis/useCertificateApi'
import { HttpMethod } from '~/types/httpmethod'
import { CertificateDcvMethod } from '~/types/servicecertificate'

/** The stub started by the current test. */
let stub: StubServer | undefined

afterEach(async () => {
  await stub?.close()
  stub = undefined
})

/** The api surface under test. */
const api = useCertificateApi()

/** A request body of a reissue. */
const REQUEST = { csrPem: 'CSR', sans: ['www.example.com'], dcvMethod: CertificateDcvMethod.Email, approverEmail: 'admin@example.com', approverEmails: null }

/** Every endpoint function with the request it must send. */
const rows: ExpectedRequest[] = [
  { name: 'fetchCertificate reads the certificate of the service', call: () => api.fetchCertificate('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/certificate' },
  { name: 'orderCertificate posts the order', call: () => api.orderCertificate('9', { ...REQUEST, organization: null }), method: HttpMethod.Post, url: '/api/portal/client/services/9/certificate', body: { ...REQUEST, organization: null } },
  { name: 'reissueCertificate posts the new request', call: () => api.reissueCertificate('9', REQUEST), method: HttpMethod.Post, url: '/api/portal/client/services/9/certificate/reissue', body: REQUEST },
  { name: 'downloadCertificate reads the issued files', call: () => api.downloadCertificate('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/certificate/download' },
]

describe('useCertificateApi', () => {
  it.each(rows)('$name', async (row) => {
    stub = await startTransport()

    await row.call()

    expectLastRequest(stub, row)
  })
})
