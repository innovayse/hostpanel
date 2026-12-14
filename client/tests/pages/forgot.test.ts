/**
 * Tests for `pages/forgot.vue`: the legacy address forwards to `/forgot-password`.
 *
 * @module tests/pages/forgot.test
 */

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mountPage } from '~/tests/helpers/mountClient'
import { stubAuthRuntime } from '~/tests/helpers/authScreens'
import ForgotPage from '~/pages/forgot.vue'
import { CLIENT_FORGOT_PASSWORD_PATH } from '~/constants/clientRoutes'

/** Stands in for Nuxt's `navigateTo`, a framework function, not ours. */
const navigate = vi.fn()

beforeEach(() => {
  navigate.mockReset()
  vi.stubGlobal('navigateTo', navigate)
})

describe('client forgot page', () => {
  it('forwards to the reset-request page, replacing the history entry', async () => {
    stubAuthRuntime()

    await mountPage(ForgotPage)

    expect(navigate).toHaveBeenCalledTimes(1)
    const [target, options] = navigate.mock.calls[0] ?? []
    expect(target).toMatchObject({ path: CLIENT_FORGOT_PASSWORD_PATH })
    expect(options).toMatchObject({ replace: true, redirectCode: 301 })
  })
})
