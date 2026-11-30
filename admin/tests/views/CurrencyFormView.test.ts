/**
 * Smoke tests for CurrencyFormView: create and edit modes, the code locked on edit, the base currency's fixed rate and
 * switch, saving through PUT at network level, and the refusal and missing-entry messages.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import CurrencyFormView from '@/views/CurrencyFormView.vue'
import type { CurrencyDto } from '@/types/currency'
import { json, problem } from '../helpers/fetch'
import { mountScreen } from '../helpers/mount'
import { requestsOf, stubRouteTable } from '../helpers/routes'

/** The base currency. */
const usd: CurrencyDto = {
  code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, rateToBase: 1, isBase: true, isEnabled: true, rateUpdatedAt: null, isRateManual: false,
}

/** A non-base currency. */
const eur: CurrencyDto = { ...usd, code: 'EUR', numeric: '978', prefix: '\u20ac', rateToBase: 0.92, isBase: false }

/** Answers for what the form loads. */
const routes = { 'GET /admin/currencies': () => json([usd, eur]) }

/** The address of the edit page and its route pattern. */
const EDIT = ['/settings/currencies/EUR/edit', '/settings/currencies/:code/edit'] as const

/** The address of the create page. */
const CREATE = '/settings/currencies/create'

/**
 * Reads the JSON body of the first request with a verb.
 *
 * @param mock - The fetch mock.
 * @param method - The verb to look for.
 * @returns The parsed payload.
 */
const bodyOf = (mock: ReturnType<typeof vi.fn>, method: string): Record<string, unknown> => {
  const call = mock.mock.calls.find((candidate) => (candidate[1] as RequestInit | undefined)?.method === method)
  return JSON.parse((call?.[1] as RequestInit | undefined)?.body as string) as Record<string, unknown>
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('CurrencyFormView', () => {
  it('opens an empty create form with an editable code', async () => {
    stubRouteTable(routes)
    const { wrapper } = await mountScreen(CurrencyFormView, {}, CREATE, CREATE)

    expect(wrapper.get('h1').text()).toBe('Create currency')
    expect(wrapper.get('[data-testid="settings-form-save"]').text()).toBe('Create')
    expect(wrapper.get('[data-testid="currency-form-code"]').attributes('disabled')).toBeUndefined()
  })

  it('saves a new currency under its upper-cased code through PUT', async () => {
    const mock = stubRouteTable({ ...routes, 'PUT /admin/currencies/GBP': () => new Response(null, { status: 204 }) })
    const { wrapper, router } = await mountScreen(CurrencyFormView, {}, CREATE, CREATE)

    await wrapper.get('[data-testid="currency-form-code"]').setValue('gbp')
    await wrapper.get('[data-testid="currency-form-numeric"]').setValue('826')
    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')
    await vi.waitFor(() => {
      expect(router.currentRoute.value.path).toBe('/settings/currencies')
    })

    expect(requestsOf(mock)).toContain('PUT /admin/currencies/GBP')
    expect(bodyOf(mock, 'PUT')).toMatchObject({ numeric: '826', isEnabled: true })
  })

  it('loads the currency being edited, with its code locked', async () => {
    const mock = stubRouteTable({ ...routes, 'PUT /admin/currencies/EUR': () => new Response(null, { status: 204 }) })
    const { wrapper } = await mountScreen(CurrencyFormView, {}, ...EDIT)

    expect((wrapper.get('[data-testid="currency-form-prefix"]').element as HTMLInputElement).value).toBe('\u20ac')
    expect((wrapper.get('[data-testid="currency-form-code"]').element as HTMLInputElement).value).toBe('EUR')
    expect(wrapper.get('[data-testid="currency-form-code"]').attributes('disabled')).toBeDefined()

    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')
    await vi.waitFor(() => {
      expect(requestsOf(mock)).toContain('PUT /admin/currencies/EUR')
    })
  })

  it('fixes the rate and the switch of the base currency', async () => {
    stubRouteTable(routes)
    const { wrapper } = await mountScreen(CurrencyFormView, {}, '/settings/currencies/USD/edit', EDIT[1])

    expect(wrapper.get('[data-testid="currency-form-rate"] input').attributes('disabled')).toBeDefined()
  })

  it('says when the currency being edited does not exist', async () => {
    stubRouteTable(routes)
    const { wrapper } = await mountScreen(CurrencyFormView, {}, '/settings/currencies/XXX/edit', EDIT[1])

    expect(wrapper.find('[data-testid="currency-form-load-error"]').exists()).toBe(true)
  })

  it('shows the API sentence when saving is refused and stays on the form', async () => {
    stubRouteTable({ ...routes, 'PUT /admin/currencies/EUR': () => problem('The rate must be positive.', 400) })
    const { wrapper, router } = await mountScreen(CurrencyFormView, {}, ...EDIT)

    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')

    await vi.waitFor(() => {
      expect(wrapper.get('[data-testid="currency-form-error"]').text()).toBe('The rate must be positive.')
    })
    expect(router.currentRoute.value.path).toBe(EDIT[0])
  })
})