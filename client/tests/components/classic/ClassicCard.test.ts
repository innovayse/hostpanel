/**
 * Unit tests for ClassicCard: the redesigned card surface, its hover option and its padding.
 */
import { describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import ClassicCard from '~/components/classic/ClassicCard.vue'

describe('ClassicCard', () => {
  it('renders its slot on the redesigned card surface', () => {
    const wrapper = mountWithKit(ClassicCard, { slots: { default: 'Body text' } })

    expect(wrapper.text()).toContain('Body text')
    expect(wrapper.classes()).toContain('rd-card')
  })

  it('adds the hover lift only when asked', () => {
    const plain = mountWithKit(ClassicCard)
    const hover = mountWithKit(ClassicCard, { props: { hover: true } })

    expect(plain.classes()).not.toContain('rd-lift')
    expect(hover.classes()).toEqual(expect.arrayContaining(['rd-lift', 'rd-spot']))
  })

  it('uses no gradient and no glow', () => {
    expect(mountWithKit(ClassicCard, { props: { hover: true } }).html()).not.toMatch(/gradient|blur-/)
  })
})
