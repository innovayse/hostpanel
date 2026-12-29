/**
 * Unit tests for DomainContactsBlock: when the contacts show, what an edit reports and the locked state.
 *
 * @module tests/components/checkout/DomainContactsBlock.test
 */

import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import DomainContactsBlock from '~/components/checkout/DomainContactsBlock.vue'
import { DomainRolesChoice } from '~/types/domainroleschoice'
import { emptyDomainRolesSelection } from '~/utils/orderDomainContacts'

/** The account owner. */
const OWNER = { firstName: 'Ada', lastName: 'Lovelace', phone: '+37411223344', email: 'ada@example.test' }

/** The choice of naming people, with nobody typed yet. */
const NAMED = { choice: DomainRolesChoice.Named, named: {} }

/**
 * Mounts the block.
 *
 * @param props - Props over the defaults.
 * @returns The wrapper.
 */
const mountBlock = (props: Record<string, unknown> = {}) =>
  mountClient(DomainContactsBlock, { props: { selection: emptyDomainRolesSelection(), owner: OWNER, ...props } })

describe('DomainContactsBlock', () => {
  it('asks nothing while the owner holds every role', () => {
    const wrapper = mountBlock()

    expect(wrapper.find('[data-testid="domain-contacts-technical"]').exists()).toBe(false)
  })

  it('shows the three contacts filled in from the owner once people are named', () => {
    const wrapper = mountBlock({ selection: NAMED })

    for (const role of ['administrative', 'technical', 'financial']) {
      expect((wrapper.find(`[data-testid="domain-contacts-${role}-firstName"]`).element as HTMLInputElement).value).toBe('Ada')
    }
  })

  it('reports an edited role and leaves the others following the owner', async () => {
    const wrapper = mountBlock({ selection: NAMED })

    await wrapper.find('[data-testid="domain-contacts-technical-firstName"]').setValue('Grace')

    expect(wrapper.emitted('update:selection')?.at(-1)).toEqual([{
      choice: DomainRolesChoice.Named,
      named: { technical: { ...OWNER, firstName: 'Grace', shareWithRegistry: false, publishInWhois: false } },
    }])
  })

  it('shows the contacts with the refusal when the API refuses a detail of the owner', () => {
    const wrapper = mountBlock({ errors: { 'domainContacts.technical.phone': 'Enter a phone.' } })

    expect(wrapper.find('[data-testid="domain-contacts-technical"]').text()).toContain('Enter a phone.')
  })

  it('offers no edit once the order is placed', () => {
    const wrapper = mountBlock({ selection: NAMED, locked: true })

    expect(wrapper.find('[data-testid="domain-contacts-locked"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="domain-contacts-technical"]').exists()).toBe(false)
  })
})
