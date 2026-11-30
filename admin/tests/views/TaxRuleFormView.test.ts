/**
 * Smoke tests for TaxRuleFormView: create and edit modes, the default rule having no region, saving through the store at
 * network level, and the refusal and missing-entry messages.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import UiCountrySelect from '@/components/ui/UiCountrySelect.vue'
import TaxRuleFormView from '@/views/TaxRuleFormView.vue'
import { TaxRuleAudience, TaxType } from '@/types/taxrule'
import type { TaxRuleDto } from '@/types/taxrule'
import { json, problem } from '../helpers/fetch'
import { mountScreen } from '../helpers/mount'
import { requestsOf, stubRouteTable } from '../helpers/routes'

/** A stored rule. */
const stored: TaxRuleDto = { id: 3, name: 'Germany VAT', country: 'DE', region: null, ratePercent: 19, isEnabled: true, type: TaxType.Gst, appliesTo: TaxRuleAudience.Businesses }

/** Answers for what the form loads. */
const routes = { 'GET /admin/tax-rules/3': () => json(stored) }

/** The address of the edit page and its route pattern. */
const EDIT = ['/settings/tax-rules/3/edit', '/settings/tax-rules/:id/edit'] as const

/** The address of the create page. */
const CREATE = '/settings/tax-rules/create'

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

describe('TaxRuleFormView', () => {
  it('opens an empty create form', async () => {
    stubRouteTable(routes)
    const { wrapper } = await mountScreen(TaxRuleFormView, {}, CREATE, CREATE)

    expect(wrapper.findAll('h1')).toHaveLength(1)
    expect((wrapper.get('[data-testid="tax-rule-form-name"]').element as HTMLInputElement).value).toBe('')
    expect(wrapper.get('[data-testid="settings-form-save"]').text()).toBe('Create')
  })

  it('saves a new rule with trimmed text and the default type and audience, then returns to the list', async () => {
    const mock = stubRouteTable({ 'POST /admin/tax-rules': () => json(9) })
    const { wrapper, router } = await mountScreen(TaxRuleFormView, {}, CREATE, CREATE)

    await wrapper.get('[data-testid="tax-rule-form-name"]').setValue('  Reduced VAT ')
    wrapper.findComponent(UiCountrySelect).vm.$emit('update:modelValue', 'DE')
    await nextTick()
    await wrapper.get('[data-testid="tax-rule-form-region"]').setValue(' Bavaria ')
    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')
    await vi.waitFor(() => {
      expect(router.currentRoute.value.path).toBe('/settings/tax-rules')
    })

    expect(bodyOf(mock, 'POST')).toMatchObject({
      name: 'Reduced VAT', country: 'DE', region: 'Bavaria', type: TaxType.Vat, appliesTo: TaxRuleAudience.All, isEnabled: true,
    })
  })

  it('loads the rule being edited, with its type and audience, and updates it with PUT', async () => {
    const mock = stubRouteTable({ ...routes, 'PUT /admin/tax-rules/3': () => new Response(null, { status: 204 }) })
    const { wrapper } = await mountScreen(TaxRuleFormView, {}, ...EDIT)

    expect((wrapper.get('[data-testid="tax-rule-form-name"]').element as HTMLInputElement).value).toBe('Germany VAT')
    expect(wrapper.get('[data-testid="tax-rule-form-type"]').text()).toContain('GST')
    expect(wrapper.get('[data-testid="tax-rule-form-applies-to"]').text()).toContain('Businesses')

    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')
    await vi.waitFor(() => {
      expect(requestsOf(mock)).toContain('PUT /admin/tax-rules/3')
    })
    expect(bodyOf(mock, 'PUT')).toMatchObject({ name: 'Germany VAT', type: TaxType.Gst, appliesTo: TaxRuleAudience.Businesses })
  })

  it('says when the rule being edited does not exist', async () => {
    stubRouteTable({ 'GET /admin/tax-rules/99': () => problem('Not found.', 404) })
    const { wrapper } = await mountScreen(TaxRuleFormView, {}, '/settings/tax-rules/99/edit', EDIT[1])

    expect(wrapper.find('[data-testid="tax-rule-form-load-error"]').exists()).toBe(true)
  })

  it('shows the API sentence when saving is refused and stays on the form', async () => {
    stubRouteTable({ ...routes, 'PUT /admin/tax-rules/3': () => problem('The rate is out of range.', 400) })
    const { wrapper, router } = await mountScreen(TaxRuleFormView, {}, ...EDIT)

    await wrapper.get('[data-testid="settings-form-save"]').trigger('click')

    await vi.waitFor(() => {
      expect(wrapper.get('[data-testid="tax-rule-form-error"]').text()).toContain('The rate is out of range.')
    })
    expect(router.currentRoute.value.path).toBe(EDIT[0])
  })
})