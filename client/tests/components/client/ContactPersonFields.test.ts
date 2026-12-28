/**
 * Unit tests for ContactPersonFields: the four fields, the refusals and the edits it reports.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ContactPersonFields from '~/components/client/ContactPersonFields.vue'
import { emptyPerson } from '~/utils/contactPerson'

describe('ContactPersonFields', () => {
  it('shows the person it is given', () => {
    const wrapper = mountClient(ContactPersonFields, {
      props: { modelValue: { firstName: 'Ada', lastName: 'Lovelace', phone: '+37410123456', email: 'ada@example.com' }, testid: 'payer' }
    })

    const valueOf = (field: string): string =>
      (wrapper.find(`[data-testid="payer-${field}"]`).element as HTMLInputElement).value
    expect(valueOf('firstName')).toBe('Ada')
    expect(valueOf('lastName')).toBe('Lovelace')
    expect(valueOf('email')).toBe('ada@example.com')
    expect(valueOf('phone')).not.toBe('')
  })

  it('shows an empty phone field when the person has no number', () => {
    const wrapper = mountClient(ContactPersonFields, { props: { modelValue: { ...emptyPerson(), phone: null }, testid: 'payer' } })

    expect((wrapper.find('[data-testid="payer-phone"]').element as HTMLInputElement).value).toBe('')
  })

  it('reports the whole person after an edit', async () => {
    const person = { firstName: 'Ada', lastName: 'Lovelace', phone: '+37410123456', email: 'ada@example.com' }
    const wrapper = mountClient(ContactPersonFields, { props: { modelValue: person, testid: 'payer' } })

    await wrapper.find('[data-testid="payer-lastName"]').setValue('King')

    expect(wrapper.emitted('update:modelValue')).toEqual([[{ ...person, lastName: 'King' }]])
  })

  it('shows the refusal of a field', () => {
    const wrapper = mountClient(ContactPersonFields, {
      props: { modelValue: emptyPerson(), errors: { phone: 'Phone number is required.' }, testid: 'payer' }
    })

    expect(wrapper.text()).toContain('Phone number is required.')
  })
})
