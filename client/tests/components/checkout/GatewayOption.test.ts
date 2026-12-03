/**
 * Unit tests for GatewayOption: the label, the icon and description chosen by the kind of the
 * gateway, the selected state and the choice it reports.
 */
import { describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import GatewayOption from '~/components/checkout/GatewayOption.vue'
import { PaymentModule } from '~/types/paymentmodule'

/**
 * Mounts a row for one gateway.
 *
 * @param module - The gateway module name.
 * @param displayName - Its display name.
 * @param modelValue - The chosen module.
 * @returns The wrapper.
 */
const mountOption = (module: string, displayName: string, modelValue?: string) =>
  mountWithKit(GatewayOption, {
    props: { method: { module, displayName, supportsStoredCredentials: false }, name: 'gw', modelValue },
    attrs: { testid: 'gw-row' },
  })

describe('GatewayOption', () => {
  it('shows the display name of a plugin gateway without a description', () => {
    const wrapper = mountOption('hosted_gateway', 'Hosted gateway')

    expect(wrapper.text()).toContain('Hosted gateway')
    expect(wrapper.text()).not.toContain('checkout.gatewayKinds')
    expect(wrapper.find('[data-testid="ui-tile"]').exists()).toBe(true)
  })

  it('describes a bank transfer as such', () => {
    const wrapper = mountOption(PaymentModule.BankTransfer, 'Bank transfer')

    expect(wrapper.text()).toContain('checkout.gatewayKinds.bankTransfer')
  })

  it('shows no description for a gateway of an unknown kind and falls back to its module name', () => {
    const wrapper = mountOption('crypto', '')

    expect(wrapper.text()).toBe('crypto')
    expect(wrapper.find('[data-testid="ui-tile"]').exists()).toBe(true)
  })

  it('marks the chosen gateway', () => {
    const on = mountOption('hosted_gateway', 'Card', 'hosted_gateway')
    const off = mountOption('hosted_gateway', 'Card', PaymentModule.BankTransfer)

    expect(on.find('[data-testid="gw-row"]').attributes('data-state')).toBe('checked')
    expect(off.find('[data-testid="gw-row"]').attributes('data-state')).toBe('unchecked')
  })

  it('reports the module of the gateway that was chosen', async () => {
    const wrapper = mountOption('hosted_gateway', 'Card')

    await wrapper.find('[data-testid="gw-row-input"]').setValue(true)

    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual(['hosted_gateway'])
  })

  it('can be chosen when it is not disabled', () => {
    const wrapper = mountOption('hosted_gateway', 'Card')

    expect(wrapper.find('[data-testid="gw-row-input"]').attributes('disabled')).toBeUndefined()
  })

  it('cannot be chosen when it is disabled', () => {
    const wrapper = mountWithKit(GatewayOption, {
      props: { method: { module: 'hosted_gateway', displayName: 'Card', supportsStoredCredentials: false }, name: 'gw', disabled: true },
      attrs: { testid: 'gw-row' },
    })

    expect(wrapper.find('[data-testid="gw-row-input"]').attributes('disabled')).toBeDefined()
  })

  it('shows the converted amount with the original-currency equivalent for a gateway that charges another currency', () => {
    const wrapper = mountWithKit(GatewayOption, {
      props: {
        method: {
          module: 'hosted_gateway',
          displayName: 'Card',
          supportsStoredCredentials: false,
          conversion: { currency: 'AMD', rate: 390, decimals: 0 },
        },
        name: 'gw',
        amount: 2.99,
        currency: 'USD',
      },
      attrs: { testid: 'gw-row' },
    })

    expect(wrapper.text()).toContain('checkout.conversion.charged')
  })

  it('names the charge currency when the amount is not known', () => {
    const wrapper = mountWithKit(GatewayOption, {
      props: {
        method: {
          module: 'hosted_gateway',
          displayName: 'Card',
          supportsStoredCredentials: false,
          conversion: { currency: 'AMD', rate: 390, decimals: 0 },
        },
        name: 'gw',
      },
      attrs: { testid: 'gw-row' },
    })

    expect(wrapper.text()).toContain('checkout.conversion.chargedIn')
  })

  it('shows no conversion note for a gateway that charges the payer currency', () => {
    const wrapper = mountOption('hosted_gateway', 'Card')

    expect(wrapper.text()).not.toContain('checkout.conversion')
  })
})
