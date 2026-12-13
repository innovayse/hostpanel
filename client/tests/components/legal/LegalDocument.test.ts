/**
 * Unit tests for LegalDocument: the hero, the numbered or icon-led sections with every content
 * kind they can hold, and the optional closing contact card.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import LegalDocument from '~/components/legal/LegalDocument.vue'
import type { LegalSection } from '~/types/legalsection'

/** A document with one plain section and one section that uses every content kind. */
const SECTIONS: LegalSection[] = [
  { id: 'intro', title: 'Introduction', paragraphs: ['First paragraph', 'Second paragraph'] },
  {
    id: 'full',
    title: 'Everything',
    icon: 'mdi:database',
    paragraphs: ['Body'],
    items: ['One', 'Two'],
    cards: [{ title: 'Card title', description: 'Card text' }],
    note: 'Remember this',
    link: { label: 'a@b.test', href: 'mailto:a@b.test' },
  },
]

describe('LegalDocument', () => {
  beforeEach(() => {
    vi.stubGlobal('useLocalePath', () => (path: string) => `/en${path}`)
  })

  it('paints the marker and the contact card with the shared redesign tokens, no template-scoped classes', () => {
    const wrapper = mountWithKit(LegalDocument, {
      props: { title: 'Terms', sections: SECTIONS, contactTitle: 'Questions?' },
    })

    expect(wrapper.find('[data-testid="legal-section-marker"]').classes()).toEqual(expect.arrayContaining(['bg-rd-accent-soft', 'text-rd-accent']))
    expect(wrapper.find('[data-testid="legal-contact"]').classes()).toContain('rd-hero')
    expect(wrapper.find('[data-testid="legal-layout"]').html()).not.toContain('tpl-classic')
  })

  it('shows the title as the h1 and the last-updated line', () => {
    const wrapper = mountWithKit(LegalDocument, {
      props: { title: 'Terms', meta: 'Last Updated: 2026-03-12', sections: SECTIONS },
    })

    expect(wrapper.find('h1').text()).toBe('Terms')
    expect(wrapper.find('[data-testid="legal-last-updated"]').text()).toBe('Last Updated: 2026-03-12')
  })

  it('omits the last-updated line when none is given', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    expect(wrapper.find('[data-testid="legal-last-updated"]').exists()).toBe(false)
  })

  it('renders one block per section, in order, with its paragraphs', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    const intro = wrapper.find('[data-testid="legal-section-intro"]')
    expect(intro.find('h2').text()).toBe('Introduction')
    expect(intro.text()).toContain('First paragraph')
    expect(intro.text()).toContain('Second paragraph')
    expect(wrapper.find('[data-testid="legal-section-full"]').exists()).toBe(true)
  })

  it('numbers a section without an icon and shows the icon of one that has it', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    const markers = wrapper.findAll('[data-testid="legal-section-marker"]')
    expect(markers[0]?.text()).toBe('1')
    expect(markers[1]?.find('[data-icon="mdi:database"]').exists()).toBe(true)
  })

  it('renders entries, cards, the note and the link of a section', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    const full = wrapper.find('[data-testid="legal-section-full"]')
    expect(full.find('[data-testid="legal-section-items"]').findAll('li')).toHaveLength(2)
    expect(full.find('[data-testid="legal-section-card"]').text()).toContain('Card title')
    expect(full.find('[data-testid="legal-section-note"]').text()).toContain('Remember this')
    expect(full.find('[data-testid="legal-section-link"]').attributes('href')).toBe('mailto:a@b.test')
  })

  it('draws a checklist without bullets', () => {
    const wrapper = mountWithKit(LegalDocument, {
      props: { title: 'Cookies', sections: [{ id: 'uses', title: 'Uses', items: ['A'], checklist: true }] },
    })

    expect(wrapper.find('[data-testid="legal-section-items"]').classes()).not.toContain('list-disc')
  })

  it('draws a bulleted list when the section is not a checklist', () => {
    const wrapper = mountWithKit(LegalDocument, {
      props: { title: 'Privacy', sections: [{ id: 'data', title: 'Data', items: ['A'] }] },
    })

    expect(wrapper.find('[data-testid="legal-section-items"]').classes()).toContain('list-disc')
  })

  it('has no contact card unless one is worded', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Cookies', sections: SECTIONS } })

    expect(wrapper.find('[data-testid="legal-contact"]').exists()).toBe(false)
  })

  it('links the contact card to the localised contact page', () => {
    const wrapper = mountWithKit(LegalDocument, {
      props: {
        title: 'Terms',
        sections: SECTIONS,
        contactTitle: 'Questions?',
        contactDescription: 'Write to us',
        contactLink: 'Contact us',
      },
    })

    const card = wrapper.find('[data-testid="legal-contact"]')
    expect(card.text()).toContain('Questions?')
    expect(card.text()).toContain('Write to us')
    expect(wrapper.find('[data-testid="legal-contact-link"]').attributes('href')).toBe('/en/contact')
  })

  it('lays the document out in the shared container with no max-w cap on the layout', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS, contactTitle: 'Questions?' } })

    const layout = wrapper.find('[data-testid="legal-layout"]')
    expect(wrapper.findAll('.container-custom').length).toBeGreaterThanOrEqual(2)
    expect(layout.classes().some(name => name.startsWith('max-w-'))).toBe(false)
    expect(layout.classes()).toContain('lg:grid-cols-[14rem_minmax(0,1fr)]')
    expect(wrapper.find('[data-testid="legal-layout"] [data-testid="legal-section-intro"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="legal-contact"]').exists()).toBe(true)
  })

  it('keeps a reading measure on the paragraphs only', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    const paragraph = wrapper.find('[data-testid="legal-section-intro"] p')
    expect(paragraph.classes()).toContain('max-w-[75ch]')
  })

  it('draws a sticky table of contents from lg up that links every section', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: SECTIONS } })

    const toc = wrapper.find('[data-testid="legal-toc"]')
    expect(toc.element.tagName).toBe('NAV')
    expect(toc.classes()).toEqual(expect.arrayContaining(['sticky', 'hidden', 'lg:flex']))
    expect(wrapper.find('[data-testid="legal-toc-intro"]').attributes('href')).toBe('#legal-section-intro')
    expect(wrapper.find('[data-testid="legal-toc-full"]').text()).toContain('Everything')
    expect(wrapper.find('#legal-section-full').exists()).toBe(true)
  })

  it('leaves the contents list out for a single section', () => {
    const wrapper = mountWithKit(LegalDocument, { props: { title: 'Terms', sections: [SECTIONS[0]] } })

    expect(wrapper.find('[data-testid="legal-toc"]').exists()).toBe(false)
  })
})
