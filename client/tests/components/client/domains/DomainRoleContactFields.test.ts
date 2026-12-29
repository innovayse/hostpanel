/**
 * Unit tests for DomainRoleContactFields: what is shown for a role and what an edit reports.
 *
 * @module tests/components/client/domains/DomainRoleContactFields.test
 */

import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import DomainRoleContactFields from '~/components/client/domains/DomainRoleContactFields.vue'
import { DomainContactRole } from '~/types/domaincontactrole'

/** The contact being edited: one answer given, the other not. */
const CONTACT = {
  firstName: 'Ada',
  lastName: 'Lovelace',
  phone: '+37411223344',
  email: 'ada@example.test',
  shareWithRegistry: true,
  publishInWhois: false,
}

/**
 * Mounts the fields of the technical contact.
 *
 * @param options - Props over the defaults and the slot.
 * @param options.props - Props over the defaults.
 * @param options.slots - Slots.
 * @returns The wrapper.
 */
const mountFields = ({ props = {}, slots = {} }: { props?: Record<string, unknown>, slots?: Record<string, string> } = {}) =>
  mountClient(DomainRoleContactFields, {
    props: { role: DomainContactRole.Technical, modelValue: CONTACT, testid: 'role', fieldTestid: 'field', ...props },
    slots,
  })

describe('DomainRoleContactFields', () => {
  it('shows the slot and the refusal of a field', () => {
    const wrapper = mountFields({ props: { errors: { phone: 'Enter a phone.' } }, slots: { default: 'Not saved yet' } })

    expect(wrapper.find('[data-testid="role"]').text()).toContain('Not saved yet')
    expect(wrapper.find('[data-testid="role"]').text()).toContain('Enter a phone.')
  })

  it('reports the whole contact with its answers after a detail is edited', async () => {
    const wrapper = mountFields()

    await wrapper.find('[data-testid="field-firstName"]').setValue('Grace')

    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([{ ...CONTACT, firstName: 'Grace' }])
  })

  it('reports each answer on its own', async () => {
    const wrapper = mountFields()

    await wrapper.find('[data-testid="field-share-input"]').setValue(false)
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([{ ...CONTACT, shareWithRegistry: false }])

    await wrapper.find('[data-testid="field-publish-input"]').setValue(true)
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([{ ...CONTACT, publishInWhois: true }])
  })
})
