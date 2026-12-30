/**
 * Tests for ProductFormModal: create and edit modes, the domain product type, the slug that follows the name until it is
 * edited by hand, the pricing grid built from the configured currencies, and the emitted payload.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import ProductFormModal from '@/components/settings/ProductFormModal.vue'
import type { CurrencyDto } from '@/types/currency'
import type { Product, ProductGroup } from '@/types/product'
import { json } from '../../helpers/fetch'
import { serverDto, serverGroupDto } from '../../helpers/serverFixtures'
import { mountScreen } from '../../helpers/mount'
import { stubRouteTable } from '../../helpers/routes'

/** The base currency. */
const usd: CurrencyDto = {
  code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, rateToBase: 1, isBase: true, isEnabled: true, rateUpdatedAt: null, isRateManual: false,
}

/** A non-base currency. */
const eur: CurrencyDto = { ...usd, code: 'EUR', numeric: '978', prefix: '€', rateToBase: 0.92, isBase: false }

/** The product groups offered. */
const groups: ProductGroup[] = [
  { id: 5, name: 'Shared', description: null, isActive: true, productCount: 2, allowedPaymentMethods: [] },
  { id: 6, name: 'Cloud', description: null, isActive: true, productCount: 0, allowedPaymentMethods: [] },
]

/** A stored product sold in the base currency only. */
const stored: Product = {
  id: 9,
  isOneTime: false,
  groupId: 6,
  name: 'Pro Plan',
  description: 'The pro plan',
  website: null,
  slug: 'pro-plan',
  packageName: 'pro',
  type: 'Vps',
  status: 'Inactive',
  pricing: { monthly: 10, annual: null, quarterly: null, semiAnnual: null, biennial: null },
  prices: [{ currencyCode: 'USD', monthly: 10, annual: null, quarterly: null, semiAnnual: null, biennial: null }],
  serverGroupId: null,
  isFeatured: true,
  sortOrder: 4,
  sku: 'PRO-1',
  metadata: '{"tier":"pro"}',
  gracePeriodDays: 30,
  isDigitalService: false,
  maxActiveServices: 50,
  onePerClient: true,
  panelOptions: { template: '5' },
  clientMayReinstall: true,
  provisionAsReseller: false,
  allowClientForcePowerOff: false,
  trial: { enabled: true, days: 30, autoConvert: false, reminderDays: [7, 2], gracePeriodDays: 5 },
  imageId: null,
  rebuildImageIds: [],
  locationIds: [],
  licenceProductId: null,
  certificateServerId: null,
}

/** What the API answers for the trial defaults and limits. */
const trialDefaults = {
  days: 14,
  autoConvert: true,
  reminderDays: [3, 1],
  gracePeriodDays: 3,
  minDays: 1,
  maxDays: 365,
  minGracePeriodDays: 0,
  maxGracePeriodDays: 30,
  maxReminders: 5,
}

/** Answers for the two lists the dialog loads on mount. */
const lists = {
  'GET /admin/server-groups': () => json([{ id: 1, name: 'Group A' }]),
  'GET /admin/currencies': () => json([usd, eur]),
  'GET /products/trial-defaults': () => json(trialDefaults),
}

/**
 * Reads the slug field of the mounted dialog.
 *
 * @param wrapper - The mounted dialog.
 * @returns The slug input's current value.
 */
const slugOf = (wrapper: Awaited<ReturnType<typeof mountScreen>>['wrapper']): string =>
  (wrapper.get('[data-testid="product-form-slug"]').element as HTMLInputElement).value

/**
 * Reads the reminder chips of the mounted dialog.
 *
 * @param wrapper - The mounted dialog.
 * @returns The chips' test ids, in the order shown.
 */
const reminderChips = (wrapper: Awaited<ReturnType<typeof mountScreen>>['wrapper']): string[] =>
  wrapper.findAll('[data-testid^="trial-reminder-"]')
    .map((chip) => chip.attributes('data-testid') ?? '')
    .filter((testid) => /^trial-reminder-\d+$/.test(testid))

/**
 * Replaces the dialog's reminders the way an operator does: removes every chip, then adds the days one by one.
 *
 * @param wrapper - The mounted dialog.
 * @param days - The reminders to add.
 * @returns A promise that settles once the days are added.
 */
const setReminders = async (wrapper: Awaited<ReturnType<typeof mountScreen>>['wrapper'], days: number[]): Promise<void> => {
  for (const testid of reminderChips(wrapper)) {
    await wrapper.get(`[data-testid="${testid.replace('reminder-', 'reminder-remove-')}"]`).trigger('click')
  }
  for (const day of days) {
    await wrapper.get('[data-testid="trial-reminder-input"] input').setValue(String(day))
    await wrapper.get('[data-testid="trial-reminder-add"]').trigger('click')
  }
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('ProductFormModal', () => {

  it('offers the four product types in create mode and starts on shared hosting', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    expect(wrapper.get('h2').text()).toBe('Create product')
    expect(wrapper.get('[data-testid="product-form-type-SharedHosting"]').attributes('aria-pressed')).toBe('true')
    expect(wrapper.find('[data-testid="product-form-type-Vps"]').exists()).toBe(true)
  })

  it('offers a digital product type card that can be chosen', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    const digital = wrapper.get('[data-testid="product-form-type-Digital"]')

    expect(digital.text()).toContain('Digital')
    await digital.trigger('click')
    expect(digital.attributes('aria-pressed')).toBe('true')
  })

  it('follows the name with a generated slug until the slug is edited by hand', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-name"]').setValue('My Great Plan!')
    expect(slugOf(wrapper)).toBe('my-great-plan')

    await wrapper.get('[data-testid="product-form-slug"]').setValue('custom')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Another')
    expect(slugOf(wrapper)).toBe('custom')
  })

  it('draws a pricing row per enabled currency, the base always on and the others off', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    expect(wrapper.find('[data-testid="product-form-price-USD"]').text()).toContain('Base')
    const eurRow = wrapper.get('[data-testid="product-form-price-EUR"]')
    expect(eurRow.get('[role="checkbox"]').attributes('aria-checked')).toBe('false')

    await eurRow.get('[role="checkbox"]').trigger('click')
    expect(eurRow.get('[role="checkbox"]').attributes('aria-checked')).toBe('true')
  })

  it('emits the payload with enabled currencies only and blank cycles as null', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-type-Vps"]').trigger('click')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')).toEqual([[{
      groupId: 5,
      name: 'Plan',
      description: null,
      website: null,
      slug: 'plan',
      packageName: null,
      imageId: '',
      rebuildImageIds: [],
      locationIds: [],
      type: 'Vps',
      prices: [{ currencyCode: 'USD', monthly: null, annual: null, quarterly: null, semiAnnual: null, biennial: null }],
      serverGroupId: null,
      isFeatured: false,
      sortOrder: 0,
      sku: '',
      metadata: '',
      gracePeriodDays: 7,
      isHidden: false,
      isDigitalService: false,
      maxActiveServices: 0,
      onePerClient: false,
      panelOptions: {},
      clientMayReinstall: false,
      allowClientForcePowerOff: false,
      provisionAsReseller: false,
      trial: { enabled: false, days: 14, autoConvert: true, reminderDays: [3, 1], gracePeriodDays: 3 },
    }]])
  })

  it('draws a price input for each of the five billing cycles in every currency row', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    for (const cycle of ['monthly', 'quarterly', 'semiAnnual', 'annual', 'biennial']) {
      expect(wrapper.find(`[data-testid="product-form-price-USD-${cycle}"] input`).exists()).toBe(true)
      expect(wrapper.find(`[data-testid="product-form-price-EUR-${cycle}"] input`).exists()).toBe(true)
    }
    expect(wrapper.get('[data-testid="product-form-prices"]').text()).toContain('Quarterly')
    expect(wrapper.get('[data-testid="product-form-prices"]').text()).toContain('Semi-annual')
    expect(wrapper.get('[data-testid="product-form-prices"]').text()).toContain('Biennial')
  })

  it('emits the prices of the cycles the operator filled and null for the rest', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-type-Vps"]').trigger('click')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form-price-USD-quarterly"] input').setValue('8.5')
    await wrapper.get('[data-testid="product-form-price-USD-biennial"] input').setValue('60')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as { prices: unknown[] }
    expect(payload.prices).toEqual([
      { currencyCode: 'USD', monthly: null, annual: null, quarterly: 8.5, semiAnnual: null, biennial: 60 },
    ])
  })

  it('opens a product with the prices it already has on the new cycles', async () => {
    stubRouteTable(lists)
    const product = { ...stored, prices: [{ currencyCode: 'USD', monthly: 10, annual: null, quarterly: 27, semiAnnual: 50, biennial: null }] }
    const { wrapper } = await mountScreen(ProductFormModal, { product, groups, saving: false })

    /**
     * Reads the USD price input of one billing cycle.
     *
     * @param cycle - The cycle key of the price field.
     * @returns The input's current value.
     */
    const valueOf = (cycle: string): string =>
      (wrapper.get(`[data-testid="product-form-price-USD-${cycle}"] input`).element as HTMLInputElement).value
    expect(valueOf('quarterly')).toBe('27.00')
    expect(valueOf('semiAnnual')).toBe('50.00')
  })

  it('opens an existing product with its trial settings', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect(wrapper.get('[data-testid="product-form-trial-enabled"]').attributes('aria-checked')).toBe('true')
    expect((wrapper.get('[data-testid="product-form-trial-days"] input').element as HTMLInputElement).value).toBe('30')
    expect(reminderChips(wrapper)).toEqual(['trial-reminder-7', 'trial-reminder-2'])
    expect((wrapper.get('[data-testid="product-form-trial-grace-period"] input').element as HTMLInputElement).value).toBe('5')
    expect(wrapper.get('[data-testid="product-form-trial-auto-convert"]').attributes('aria-checked')).toBe('false')
  })

  it('hides the trial fields until the trial is turned on, then emits what the operator set', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    expect(wrapper.find('[data-testid="product-form-trial-days"]').exists()).toBe(false)
    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form-trial-enabled"]').trigger('click')
    await wrapper.get('[data-testid="product-form-trial-days"] input').setValue('21')
    await setReminders(wrapper, [2, 5, 1])
    await wrapper.get('[data-testid="product-form-trial-grace-period"] input').setValue('4')
    await wrapper.get('[data-testid="product-form-trial-auto-convert"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({
      trial: { enabled: true, days: 21, autoConvert: false, reminderDays: [5, 2, 1], gracePeriodDays: 4 },
    })
  })

  it('starts a new product with the trial defaults the API gave', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    await wrapper.get('[data-testid="product-form-trial-enabled"]').trigger('click')

    expect((wrapper.get('[data-testid="product-form-trial-days"] input').element as HTMLInputElement).value).toBe('14')
    expect(reminderChips(wrapper)).toEqual(['trial-reminder-3', 'trial-reminder-1'])
    expect((wrapper.get('[data-testid="product-form-trial-grace-period"] input').element as HTMLInputElement).value).toBe('3')
  })

  it('starts with empty trial fields when the defaults cannot be read', async () => {
    stubRouteTable({ ...lists, 'GET /products/trial-defaults': () => json({ type: 'X', title: 'x', status: 500 }, 500) })
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    await wrapper.get('[data-testid="product-form-trial-enabled"]').trigger('click')

    expect((wrapper.get('[data-testid="product-form-trial-days"] input').element as HTMLInputElement).value).toBe('')
    expect(reminderChips(wrapper)).toEqual([])
  })

  it('refuses a trial length outside the range the API gave', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    await wrapper.get('[data-testid="product-form-trial-days"] input').setValue('0')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')).toBeUndefined()
    expect(wrapper.get('[data-testid="product-form-trial-error"]').text()).toContain('1 to 365')
  })

  it('refuses to save when the trial is shortened below one of its reminders', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    await wrapper.get('[data-testid="product-form-trial-days"] input').setValue('5')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')).toBeUndefined()
    expect(wrapper.find('[data-testid="trial-reminder-outside"]').exists()).toBe(true)
  })

  it('refuses to save while a refused reminder is still in the field, so it is not dropped unnoticed', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    await setReminders(wrapper, [99])
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')).toBeUndefined()
    expect(wrapper.find('[data-testid="trial-reminder-refusal"]').exists()).toBe(true)
  })

  it('saves with the trial off even when the hidden trial fields were left invalid, keeping the stored settings', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    await wrapper.get('[data-testid="product-form-trial-days"] input').setValue('0')
    await wrapper.get('[data-testid="product-form-trial-enabled"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({
      trial: { enabled: false, days: 30, autoConvert: false, reminderDays: [7, 2], gracePeriodDays: 5 },
    })
  })

  it('shows the API message for the trial settings while the trial is switched off', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, {
      product: { ...stored, trial: { ...stored.trial, enabled: false } },
      groups,
      saving: false,
      fieldErrors: { trial: 'The trial must last from 1 to 365 days.' },
    })

    expect(wrapper.find('[data-testid="product-form-trial-days"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="product-form-trial-error"]').text()).toContain('The trial must last')
  })

  it('shows the API message for the trial settings and clears it when a trial field changes', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, {
      product: stored,
      groups,
      saving: false,
      fieldErrors: { trial: 'The trial must last from 1 to 365 days.' },
    })

    expect(wrapper.get('[data-testid="product-form-trial-error"]').text()).toContain('The trial must last from 1 to 365 days.')
    await wrapper.get('[data-testid="product-form-trial-days"] input').setValue('10')

    expect(wrapper.emitted('clearFieldError')).toEqual([['trial']])
  })

  it('emits the recommended flag and the sort order the operator set', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form-featured"]').trigger('click')
    await wrapper.get('[data-testid="product-form-sort-order"] input').setValue('7')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ isFeatured: true, sortOrder: 7 })
  })

  it('emits the hidden flag when the operator turns Hidden on for a new product', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form-hidden"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ isHidden: true })
  })

  it('emits the order limits the operator sets for a new product', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-name"]').setValue('AI Hosting Beta')
    await wrapper.get('[data-testid="product-form-max-active-services"] input').setValue('50')
    await wrapper.get('[data-testid="product-form-one-per-client"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ maxActiveServices: 50, onePerClient: true })
  })

  it('opens a product with its order limits and emits 0 once the operator clears the cap', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect((wrapper.get('[data-testid="product-form-max-active-services"] input').element as HTMLInputElement).value).toBe('50')
    expect(wrapper.get('[data-testid="product-form-one-per-client"]').attributes('aria-checked')).toBe('true')

    await wrapper.get('[data-testid="product-form-max-active-services"] input').setValue('')
    await wrapper.get('[data-testid="product-form-one-per-client"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ maxActiveServices: 0, onePerClient: false })
  })

  it('opens an inactive product as hidden and emits isHidden false once the operator turns it off', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect(wrapper.get('[data-testid="product-form-hidden"]').attributes('aria-checked')).toBe('true')
    await wrapper.get('[data-testid="product-form-hidden"]').trigger('click')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ isHidden: false })
  })

  it('opens an existing product with its recommended flag and sort order', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect(wrapper.get('[data-testid="product-form-featured"]').attributes('aria-checked')).toBe('true')
    expect((wrapper.get('[data-testid="product-form-sort-order"] input').element as HTMLInputElement).value).toBe('4')
  })

  it('opens an existing product without the type cards and with its values', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect(wrapper.get('h2').text()).toBe('Edit product')
    expect(wrapper.find('[data-testid="product-form-type-Vps"]').exists()).toBe(false)
    expect((wrapper.get('[data-testid="product-form-name"]').element as HTMLInputElement).value).toBe('Pro Plan')
    expect(wrapper.get('[data-testid="product-form-hidden"]').attributes('aria-checked')).toBe('true')
  })

  it('starts a new product with no SKU, no metadata and the default grace period', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    expect((wrapper.get('[data-testid="product-form-sku"]').element as HTMLInputElement).value).toBe('')
    expect((wrapper.get('[data-testid="product-form-metadata"]').element as HTMLTextAreaElement).value).toBe('')
    expect((wrapper.get('[data-testid="product-form-grace-period"] input').element as HTMLInputElement).value).toBe('7')
  })

  it('opens an existing product with its SKU, metadata and grace period', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    expect((wrapper.get('[data-testid="product-form-sku"]').element as HTMLInputElement).value).toBe('PRO-1')
    expect((wrapper.get('[data-testid="product-form-metadata"]').element as HTMLTextAreaElement).value).toBe('{"tier":"pro"}')
    expect((wrapper.get('[data-testid="product-form-grace-period"] input').element as HTMLInputElement).value).toBe('30')
  })

  it('emits the SKU, metadata and grace period the operator typed, trimmed', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-type-Digital"]').trigger('click')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Credits')
    await wrapper.get('[data-testid="product-form-sku"]').setValue('  CREDITS-100 ')
    await wrapper.get('[data-testid="product-form-metadata"]').setValue(' {"credits": 100} ')
    await wrapper.get('[data-testid="product-form-grace-period"] input').setValue('14')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({
      type: 'Digital', sku: 'CREDITS-100', metadata: '{"credits": 100}', gracePeriodDays: 14,
    })
  })

  it('sends empty text for a cleared SKU and metadata so the API clears the stored ones', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    await wrapper.get('[data-testid="product-form-sku"]').setValue('')
    await wrapper.get('[data-testid="product-form-metadata"]').setValue('')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ sku: '', metadata: '' })
  })

  it('carries the digital service switch: off for a new product, the stored value on edit, and the new value on save', async () => {
    stubRouteTable(lists)
    const created = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    expect(created.wrapper.get('[data-testid="product-form-digital-service"]').attributes('aria-checked')).toBe('false')

    const edited = await mountScreen(ProductFormModal, { product: { ...stored, isDigitalService: true }, groups, saving: false })
    const toggle = edited.wrapper.get('[data-testid="product-form-digital-service"]')
    expect(toggle.attributes('aria-checked')).toBe('true')

    await toggle.trigger('click')
    await edited.wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(edited.wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ isDigitalService: false })
  })

  it('shows the API field errors under the SKU, metadata and grace period inputs', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, {
      product: null,
      groups,
      saving: false,
      fieldErrors: { sku: 'SKU taken.', metadata: 'Too large.', gracePeriodDays: 'Out of range.' },
    })

    expect(wrapper.text()).toContain('SKU taken.')
    expect(wrapper.text()).toContain('Too large.')
    expect(wrapper.text()).toContain('Out of range.')
    expect(wrapper.get('[data-testid="product-form-sku"]').attributes('aria-invalid')).toBe('true')
  })

  it('asks to drop the API message of a field as soon as the operator changes that field', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, {
      product: null,
      groups,
      saving: false,
      fieldErrors: { sku: 'SKU taken.', metadata: 'Too large.', gracePeriodDays: 'Out of range.' },
    })

    await wrapper.get('[data-testid="product-form-sku"]').setValue('NEW-1')
    expect(wrapper.emitted('clearFieldError')).toEqual([['sku']])

    await wrapper.get('[data-testid="product-form-metadata"]').setValue('{}')
    await wrapper.get('[data-testid="product-form-grace-period"] input').setValue('14')
    expect(wrapper.emitted('clearFieldError')).toEqual([['sku'], ['metadata'], ['gracePeriodDays']])
  })

  it('does not ask to drop a message for a field the API did not refuse', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, {
      product: null, groups, saving: false, fieldErrors: { sku: 'SKU taken.' },
    })

    await wrapper.get('[data-testid="product-form-metadata"]').setValue('{}')

    expect(wrapper.emitted('clearFieldError')).toBeUndefined()
  })

  it('offers a domain product type card in create mode', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    const domain = wrapper.get('[data-testid="product-form-type-Domain"]')

    expect(domain.text()).toContain('Domain')
    await domain.trigger('click')
    expect(domain.attributes('aria-pressed')).toBe('true')
  })

  it('hides the hosting fields, the trial, the limits and the pricing grid for a domain product and says the domain price list prices it', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })
    const hidden = [
      'product-form-package', 'product-form-server-group', 'product-form-grace-period', 'product-form-max-active-services',
      'product-form-trial-enabled', 'product-form-prices', 'product-form-featured',
      'product-form-one-per-client',
    ]
    for (const testid of hidden) {
      expect(wrapper.find(`[data-testid="${testid}"]`).exists(), testid).toBe(true)
    }
    expect(wrapper.find('[data-testid="product-form-domain-notice"]').exists()).toBe(false)

    await wrapper.get('[data-testid="product-form-type-Domain"]').trigger('click')

    for (const testid of hidden) {
      expect(wrapper.find(`[data-testid="${testid}"]`).exists(), testid).toBe(false)
    }
    expect(wrapper.get('[data-testid="product-form-domain-notice"]').text()).toContain('domain price list')
    expect(wrapper.find('[data-testid="product-form-name"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-hidden"]').exists()).toBe(true)
  })

  it('emits a domain product with no package, server group, limits or trial and the base currency at zero', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-type-Domain"]').trigger('click')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Domain Registration')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    expect(wrapper.emitted('save')).toEqual([[{
      groupId: 5,
      name: 'Domain Registration',
      description: null,
      website: null,
      slug: 'domain-registration',
      packageName: null,
      type: 'Domain',
      prices: [{ currencyCode: 'USD', monthly: 0, annual: 0, quarterly: null, semiAnnual: null, biennial: null }],
      serverGroupId: null,
      isFeatured: false,
      sortOrder: 0,
      sku: '',
      metadata: '',
      isHidden: false,
      isDigitalService: false,
      maxActiveServices: 0,
      onePerClient: false,
    }]])
  })

  it('brings the hosting fields back when the type is switched from domain to a hosting type', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    await wrapper.get('[data-testid="product-form-type-Domain"]').trigger('click')
    await wrapper.get('[data-testid="product-form-type-Vps"]').trigger('click')
    await wrapper.get('[data-testid="product-form-name"]').setValue('Plan')
    await wrapper.get('[data-testid="product-form-package"]').setValue('pro')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
    expect(payload.type).toBe('Vps')
    expect(payload.packageName).toBe('pro')
    expect(payload.trial).toBeDefined()
  })

  it('opens an existing domain product without the hosting fields and saves it with a zero price', async () => {
    stubRouteTable(lists)
    const domainProduct: Product = {
      ...stored,
      id: 11,
      name: 'Domain Registration',
      slug: 'domain-registration',
      type: 'Domain',
      status: 'Active',
      packageName: null,
      serverGroupId: null,
      isFeatured: false,
      onePerClient: false,
      maxActiveServices: null,
      pricing: { monthly: 0, annual: 0, quarterly: null, semiAnnual: null, biennial: null },
      prices: [{ currencyCode: 'USD', monthly: 0, annual: 0, quarterly: null, semiAnnual: null, biennial: null }],
      trial: { enabled: false, days: 14, autoConvert: true, reminderDays: [3, 1], gracePeriodDays: 3 },
    }
    const { wrapper } = await mountScreen(ProductFormModal, { product: domainProduct, groups, saving: false })

    expect(wrapper.find('[data-testid="product-form-package"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="product-form-prices"]').exists()).toBe(false)
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
    expect(payload.type).toBe('Domain')
    expect(payload.prices).toEqual([{ currencyCode: 'USD', monthly: 0, annual: 0, quarterly: null, semiAnnual: null, biennial: null }])
    expect(payload.packageName).toBeNull()
    expect(payload.serverGroupId).toBeNull()
    expect(payload).not.toHaveProperty('trial')
  })

  it('closes from Cancel and blocks Save while saving', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: true })

    expect(wrapper.get('[data-testid="product-form-save"]').attributes('disabled')).toBeDefined()
    await wrapper.get('[data-testid="product-form-cancel"]').trigger('click')
    expect(wrapper.emitted('close')).toHaveLength(1)
  })

  it('draws its fields as placeholders under their captions until the lists it is built from are read', async () => {
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(() => undefined)))
    const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

    expect(wrapper.findAll('[data-testid="ui-field-skeleton"]').length).toBeGreaterThan(0)
    expect(wrapper.text()).toContain('Product Name')
    expect(wrapper.find('[data-testid="product-form-name"]').exists()).toBe(false)
  })

  it('shows and saves the panel options and the client reinstall switch of a hosting product', async () => {
    stubRouteTable(lists)
    const { wrapper } = await mountScreen(ProductFormModal, { product: stored, groups, saving: false })

    const options = wrapper.get('[data-testid="product-form-panel-options"]')
    expect((options.element as HTMLTextAreaElement).value).toBe('template=5')
    await options.setValue('template=7\nmemory = 2048\nnot a pair')
    await wrapper.get('[data-testid="product-form"]').trigger('submit')

    const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
    expect(payload.panelOptions).toEqual({ template: '7', memory: '2048' })
    expect(payload.clientMayReinstall).toBe(true)
  })

  describe('reseller accounts', () => {
    /** The lists of a server group whose one server is on the module `module`, served by a plugin that does or does not support resellers. */
    const listsWithPanel = (supportsReseller: boolean) => ({
      ...lists,
      'GET /admin/server-groups': () => json([serverGroupDto({ id: 1, servers: [serverDto({ module: 'examplepanel' })] })]),
      'GET /admin/servers/modules': () => json([{ id: 'examplepanel', name: 'Example panel', source: 'Plugin', supportsReseller }]),
    })

    it("offers the choice only when the group's panel plugin supports resellers, and saves it", async () => {
      stubRouteTable(listsWithPanel(true))
      const { wrapper } = await mountScreen(ProductFormModal, { product: { ...stored, serverGroupId: 1 }, groups, saving: false })

      await wrapper.get('[data-testid="product-form-provision-as-reseller"]').trigger('click')
      await wrapper.get('[data-testid="product-form"]').trigger('submit')

      const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
      expect(payload.provisionAsReseller).toBe(true)
    })

    it("hides the choice and sends it off when the group's panel plugin has no reseller support", async () => {
      stubRouteTable(listsWithPanel(false))
      const { wrapper } = await mountScreen(ProductFormModal, { product: { ...stored, serverGroupId: 1, provisionAsReseller: true }, groups, saving: false })

      expect(wrapper.find('[data-testid="product-form-provision-as-reseller"]').exists()).toBe(false)
      await wrapper.get('[data-testid="product-form"]').trigger('submit')

      const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
      expect(payload.provisionAsReseller).toBe(false)
    })
  })

  describe('certificate products', () => {
    /** The lists of a server group with one server on a plain module and one certificate authority account served by a plugin. */
    const listsWithAuthority = {
      ...lists,
      'GET /admin/server-groups': () => json([serverGroupDto({
        id: 1,
        servers: [serverDto({ id: 1, name: 'web', module: 'Linux' }), serverDto({ id: 2, name: 'ca-one', module: 'exampleca' })],
      })]),
      'GET /admin/servers/modules': () => json([{ id: 'exampleca', name: 'Example CA', source: 'Plugin', supportsReseller: false }]),
      'GET /admin/servers/2/certificate/products': () => json([
        { id: 'dv-1', name: 'Domain certificate', validationLevel: 'Domain', coverage: 'Single', maxSans: 1, termsMonths: [12], cost: null, currency: null },
      ]),
    }

    /** A stored certificate product on the authority account 2. */
    const certificate: Product = { ...stored, type: 'Ssl', packageName: 'dv-1', serverGroupId: 1, certificateServerId: 2, panelOptions: {} }

    it('offers the certificate product type card', async () => {
      stubRouteTable(lists)
      const { wrapper } = await mountScreen(ProductFormModal, { product: null, groups, saving: false })

      const ssl = wrapper.get('[data-testid="product-form-type-Ssl"]')
      await ssl.trigger('click')

      expect(ssl.attributes('aria-pressed')).toBe('true')
    })

    it('asks the operator for the certificate server and offers only the group plugin servers', async () => {
      stubRouteTable(listsWithAuthority)
      const { wrapper } = await mountScreen(ProductFormModal, { product: { ...certificate, certificateServerId: null }, groups, saving: false })

      const picker = wrapper.get('[data-testid="product-form-certificate-server"]')
      await picker.get('button').trigger('click')
      const labels = picker.findAll('[data-testid="ui-select-option-label"]').map(option => option.text())

      expect(labels).toEqual(['ca-one'])
      expect(wrapper.find('[data-testid="product-form-certificate-product"]').exists()).toBe(false)
    })

    it('opens a certificate product with its server and product, and saves both without hosting fields', async () => {
      stubRouteTable(listsWithAuthority)
      const { wrapper } = await mountScreen(ProductFormModal, { product: certificate, groups, saving: false })

      expect(wrapper.find('[data-testid="product-form-certificate-product"]').exists()).toBe(true)
      await wrapper.get('[data-testid="product-form"]').trigger('submit')

      const payload = (wrapper.emitted('save')?.[0]?.[0] ?? {}) as Record<string, unknown>
      expect(payload).toMatchObject({ packageName: 'dv-1', certificateServerId: 2, serverGroupId: 1 })
      expect(payload).not.toHaveProperty('imageId')
      expect(payload).not.toHaveProperty('panelOptions')
    })
  })
})
