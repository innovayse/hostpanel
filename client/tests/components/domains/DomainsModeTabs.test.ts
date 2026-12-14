/**
 * Unit tests for DomainsModeTabs: the register / transfer switch shared by the domain search and the
 * transfer page links both modes and marks the current one.
 */
import { beforeEach, describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { stubPublicPageRuntime } from '~/tests/helpers/publicPage'
import DomainsModeTabs from '~/components/domains/DomainsModeTabs.vue'

describe('DomainsModeTabs', () => {
  beforeEach(() => {
    stubPublicPageRuntime()
  })

  it('links both modes and marks the current one', () => {
    const wrapper = mountWithKit(DomainsModeTabs, { props: { active: 'transfer' } })

    expect(wrapper.find('[data-testid="domains-tab-register"]').attributes('href')).toBe('/en/domains')
    expect(wrapper.find('[data-testid="domains-tab-transfer"]').attributes('href')).toBe('/en/domains/transfer')
    expect(wrapper.find('[data-testid="domains-tab-transfer"]').attributes('aria-current')).toBe('page')
    expect(wrapper.find('[data-testid="domains-tab-register"]').attributes('aria-current')).toBeUndefined()
  })

  it('takes the test id prefix of the screen that hosts it', () => {
    const wrapper = mountWithKit(DomainsModeTabs, { props: { active: 'register', testidPrefix: 'classic-domains-tab' } })

    expect(wrapper.find('[data-testid="classic-domains-tab-register"]').attributes('aria-current')).toBe('page')
  })
})
