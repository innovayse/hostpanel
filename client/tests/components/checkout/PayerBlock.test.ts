/**
 * Unit tests for CheckoutPayerBlock: when the four fields show and what it reports.
 *
 * @module tests/components/checkout/PayerBlock.test
 */

import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import PayerBlock from '~/components/checkout/PayerBlock.vue'
import type { PayerSelection } from '~/types/payerselection'
import { PayerChoice } from '~/types/payerchoice'
import { emptyPayerSelection } from '~/utils/payer'

/** A complete account. */
const ACCOUNT = { firstName: 'Ada', lastName: 'L', phone: '+37411223344', email: 'ada@example.test' }

/** The fields group. */
const FIELDS = '[data-testid="payer-fields"]'

/**
 * Mounts the block.
 *
 * @param props - Props beyond the required ones.
 * @returns The wrapper.
 */
const mountBlock = (props: Record<string, unknown> = {}) =>
  mountClient(PayerBlock, { props: { selection: emptyPayerSelection(), account: ACCOUNT, ...props } })

describe('CheckoutPayerBlock', () => {
  it('shows no fields while the owner pays with a complete account', () => {
    expect(mountBlock({ completable: true }).find(FIELDS).exists()).toBe(false)
  })

  it('reports the choice of another person', async () => {
    const wrapper = mountBlock()

    await wrapper.find('[data-testid="payer-other-input"]').trigger('change')

    expect(wrapper.emitted('update:selection')?.[0]).toEqual([{ choice: PayerChoice.Other, own: null, other: null }])
  })

  it('prefills the other person from the account and keeps the edit under that choice', async () => {
    const selection: PayerSelection = { choice: PayerChoice.Other, own: null, other: null }
    const wrapper = mountBlock({ selection })
    const first = wrapper.find('[data-testid="payer-fields-firstName"]')

    expect((first.element as HTMLInputElement).value).toBe('Ada')
    await first.setValue('Bo')

    expect(wrapper.emitted('update:selection')?.[0]).toEqual([{ ...selection, other: { ...ACCOUNT, firstName: 'Bo' } }])
  })

  it('shows the number that is sent after switching who pays back and forth', async () => {
    const wrapper = mountBlock({ selection: { choice: PayerChoice.Other, own: null, other: null }, completable: true, account: { ...ACCOUNT, email: '' } })
    const phone = () => wrapper.find('[data-testid="payer-fields-phone"]')
    await phone().setValue('55667788')
    const [selection] = wrapper.emitted<PayerSelection[]>('update:selection')?.[0] ?? []
    await wrapper.setProps({ selection })
    const typed = (phone().element as HTMLInputElement).value

    await wrapper.setProps({ selection: { ...selection, choice: PayerChoice.Self } })
    await wrapper.setProps({ selection })

    expect((phone().element as HTMLInputElement).value).toBe(typed)
  })

  it('keeps only the fields the owner edited', async () => {
    const wrapper = mountBlock({ account: { ...ACCOUNT, lastName: '' }, completable: true })

    await wrapper.find('[data-testid="payer-fields-lastName"]').setValue('King')

    expect(wrapper.emitted('update:selection')?.[0]).toEqual([{ choice: PayerChoice.Self, own: { lastName: 'King' }, other: null }])
  })

  it('asks a signed-in owner to complete an incomplete account, but not a guest', () => {
    const account = { ...ACCOUNT, phone: '' }

    expect(mountBlock({ account, completable: true }).find('[data-testid="payer-incomplete"]').exists()).toBe(true)
    expect(mountBlock({ account }).find(FIELDS).exists()).toBe(false)
  })

  it('shows the fields and the refusal of a refused payer', () => {
    const wrapper = mountBlock({ errors: { phone: 'Enter a phone.' } })

    expect(wrapper.find(FIELDS).text()).toContain('Enter a phone.')
  })

  it('locks the choice and points to the invoice once the order is placed', () => {
    const wrapper = mountBlock({ selection: { choice: PayerChoice.Other, own: null, other: null }, lockedLink: '/invoices/5' })

    expect(wrapper.find('[data-testid="payer-locked-link"]').attributes('href')).toBe('/invoices/5')
    expect(wrapper.find(FIELDS).exists()).toBe(false)
    expect(wrapper.find('[data-testid="payer-self-input"]').attributes('disabled')).toBeDefined()
  })
})
