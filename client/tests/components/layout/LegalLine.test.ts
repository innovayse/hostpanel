/**
 * Unit tests for LayoutLegalLine: the copyright names the operator's legal entity, then its tax identifier
 * and registered address, each only when set.
 */
import { describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { stubLocale } from '~/tests/helpers/runtimeStubs'
import { useTemplateGlobals } from '~/tests/helpers/templateGlobals'
import LayoutLegalLine from '~/components/layout/LegalLine.vue'

const { loadGlobals } = useTemplateGlobals()

describe('LayoutLegalLine', () => {
  it('names the legal entity with its tax identifier and address', async () => {
    await loadGlobals({ settings: { 'portal.legal.company_name': 'Example LLC', 'portal.legal.tax_id': 'TIN-1', 'portal.legal.address': '1 Main St' } })
    const wrapper = mountWithKit(LayoutLegalLine)

    expect(wrapper.find('[data-testid="legal-line-name"]').text()).toBe(`© ${new Date().getFullYear()} Example LLC`)
    expect(wrapper.find('[data-testid="legal-line-tax-id"]').text()).toBe('legal.taxId TIN-1')
    expect(wrapper.find('[data-testid="legal-line-address"]').text()).toBe('1 Main St')
  })

  it('shows the name and the address in the visitor language, and the default where that language has none', async () => {
    await loadGlobals({
      settings: {
        'portal.legal.company_name': 'Example LLC',
        'portal.legal.company_name.ru': 'ООО «Пример»',
        'portal.legal.address': '1 Main St'
      }
    })
    stubLocale('ru')
    const wrapper = mountWithKit(LayoutLegalLine)

    expect(wrapper.find('[data-testid="legal-line-name"]').text()).toContain('ООО «Пример»')
    expect(wrapper.find('[data-testid="legal-line-address"]').text()).toBe('1 Main St')
  })

  it('falls back to the site name and hides what is not set', async () => {
    await loadGlobals({ settings: { 'portal.site.name': 'Example' } })
    const wrapper = mountWithKit(LayoutLegalLine)

    expect(wrapper.find('[data-testid="legal-line-name"]').text()).toContain('Example')
    expect(wrapper.find('[data-testid="legal-line-tax-id"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="legal-line-address"]').exists()).toBe(false)
  })
})
