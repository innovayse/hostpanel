/**
 * Unit tests for UiButton: element choice, variants and sizes, disabled and loading state, and
 * that listeners reach the root element.
 */
import { describe, expect, it, vi } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import UiButton from '~/components/ui/UiButton.vue'
import UiInput from '~/components/ui/UiInput.vue'
import { UiButtonVariant, UiSize } from '~/utils/ui/enums'
import { BUTTON_SIZE_CLASSES, CONTROL_SIZE_CLASSES } from '~/utils/ui/tones'

describe('UiButton', () => {
  it('renders a type=button button with its slot', () => {
    const wrapper = mountWithKit(UiButton, { slots: { default: 'Save' } })

    expect(wrapper.element.tagName).toBe('BUTTON')
    expect(wrapper.attributes('type')).toBe('button')
    expect(wrapper.text()).toBe('Save')
  })

  it('wraps a long label on a phone and keeps it on one line from sm up, in every variant', () => {
    for (const variant of Object.values(UiButtonVariant)) {
      const classes = mountWithKit(UiButton, { props: { variant } }).classes()
      expect(classes).toEqual(expect.arrayContaining(['max-w-full', 'whitespace-normal', 'break-words', 'sm:whitespace-nowrap']))
    }
  })

  it('shares each size step minimum height with the text controls so a row lines up', () => {
    for (const size of Object.values(UiSize)) {
      /**
       * Reads the minimum-height class out of a class list.
       *
       * @param classes Space-separated class list.
       * @returns The `min-h-*` class.
       */
      const height = (classes: string): string => classes.split(' ').find(c => c.startsWith('min-h-'))!

      expect(height(BUTTON_SIZE_CLASSES[size])).toBe(height(CONTROL_SIZE_CLASSES[size]))
    }
  })

  it.each([
    [UiButtonVariant.Primary, 'rd-btn-brand'],
    [UiButtonVariant.Danger, 'bg-rd-bad'],
    [UiButtonVariant.Outline, 'border-rd-accent-edge'],
    [UiButtonVariant.Ghost, 'hover:bg-rd-surface-2'],
    [UiButtonVariant.Subtle, 'bg-rd-accent-soft'],
  ])('applies the %s variant classes', (variant, expected) => {
    const wrapper = mountWithKit(UiButton, { props: { variant } })

    expect(wrapper.classes()).toContain(expected)
  })

  it('applies the size classes', () => {
    const wrapper = mountWithKit(UiButton, { props: { size: UiSize.Lg } })

    expect(wrapper.classes()).toEqual(expect.arrayContaining(['px-5', 'sm:px-6']))
  })

  it('stretches with fullWidth', () => {
    const wrapper = mountWithKit(UiButton, { props: { fullWidth: true } })

    expect(wrapper.classes()).toContain('w-full')
  })

  it('is large-radius by default and fully rounded with pill, bare included', () => {
    expect(mountWithKit(UiButton).classes()).toContain('rounded-[var(--rd-r)]')
    expect(mountWithKit(UiButton, { props: { pill: true } }).classes()).toContain('rounded-full')
    expect(mountWithKit(UiButton, { props: { pill: true } }).classes()).not.toContain('rounded-[var(--rd-r)]')
    expect(mountWithKit(UiButton, { props: { variant: UiButtonVariant.Bare, pill: true } }).classes()).toContain('rounded-full')
  })

  it('is styled as the primary variant when no variant is given', () => {
    expect(mountWithKit(UiButton).classes()).toEqual(expect.arrayContaining(['ui-btn-primary', 'rd-btn-brand']))
  })

  it('is disabled when disabled', () => {
    const wrapper = mountWithKit(UiButton, { props: { disabled: true } })

    expect(wrapper.attributes('disabled')).toBeDefined()
  })

  it('is disabled, marked busy and shows a spinner beside its label while loading', () => {
    const wrapper = mountWithKit(UiButton, { props: { loading: true }, slots: { default: 'Save' } })

    expect(wrapper.attributes('disabled')).toBeDefined()
    expect(wrapper.attributes('aria-busy')).toBe('true')
    expect(wrapper.text()).toContain('Save')
    expect(wrapper.find('svg.animate-spin').exists()).toBe(true)
  })

  it('renders an anchor with target and rel for href', () => {
    const wrapper = mountWithKit(UiButton, { props: { href: 'https://example.com', target: '_blank', rel: 'noopener' } })

    expect(wrapper.element.tagName).toBe('A')
    expect(wrapper.attributes('href')).toBe('https://example.com')
    expect(wrapper.attributes('target')).toBe('_blank')
    expect(wrapper.attributes('rel')).toBe('noopener')
  })

  it('renders a link to the route for to', () => {
    const wrapper = mountWithKit(UiButton, { props: { to: '/pricing' } })

    expect(wrapper.element.tagName).toBe('A')
    expect(wrapper.attributes('href')).toBe('/pricing')
  })

  it('passes click listeners and data-testid to the root', async () => {
    const onClick = vi.fn()
    const wrapper = mountWithKit(UiButton, { attrs: { onClick, 'data-testid': 'save-button' } })

    await wrapper.trigger('click')

    expect(onClick).toHaveBeenCalledTimes(1)
    expect(wrapper.attributes('data-testid')).toBe('save-button')
  })

  it('is structure only when bare: no palette and no padding step', () => {
    const wrapper = mountWithKit(UiButton, { props: { variant: UiButtonVariant.Bare } })

    expect(wrapper.classes()).toContain('inline-flex')
    expect(wrapper.classes()).not.toContain('px-4')
    expect(wrapper.classes().some(name => name.startsWith('bg-'))).toBe(false)
  })

  it('takes a kit size step on a bare button only when one is given', () => {
    const sized = mountWithKit(UiButton, { props: { variant: UiButtonVariant.Bare, size: UiSize.Lg } })

    expect(sized.classes()).toEqual(expect.arrayContaining(['sm:min-h-14', 'sm:px-6', 'sm:text-lg']))
    expect(sized.classes().some(name => name.startsWith('bg-'))).toBe(false)
  })

  it('draws a bare button and a field of the same step with the same height and vertical padding', () => {
    for (const size of Object.values(UiSize)) {
      const button = mountWithKit(UiButton, { props: { variant: UiButtonVariant.Bare, size } }).classes()
      const field = mountWithKit(UiInput, { props: { size, placeholder: 'x' } }).find('input').classes()

      /**
       * Keeps the classes that set a control's height and vertical padding (a field keeps 16px type on phones, so type size may differ).
       *
       * @param classes Class list of the rendered element.
       * @returns The height and vertical padding classes.
       */
      const shape = (classes: string[]): string[] => classes.filter(name => /^(sm:)?min-h-|^(sm:)?py-/.test(name))

      expect(shape(button)).toEqual(shape(field))
      expect(shape(button).length).toBeGreaterThan(0)
    }
  })

  it('does not animate the outline, so a mouse press never flashes one', () => {
    const classes = mountWithKit(UiButton, { slots: { default: 'Go' } }).find('button').classes()

    expect(classes).toContain('transition')
    expect(classes).not.toContain('transition-all')
  })

  it('offsets the focus ring from the surface in both themes', () => {
    const classes = mountWithKit(UiButton, { slots: { default: 'Go' } }).find('button').classes()

    expect(classes).toContain('ring-offset-rd-surface')
    expect(classes).toContain('focus-visible:ring-offset-rd-surface')
  })

  it('lightens the outline variant on dark surfaces', () => {
    const classes = mountWithKit(UiButton, { props: { variant: UiButtonVariant.Outline } }).classes()

    expect(classes).toContain('text-rd-accent')
    expect(classes).toContain('border-rd-accent-edge')
  })

  it('carries the template hook classes classic.css restyles', () => {
    const wrapper = mountWithKit(UiButton, { props: { variant: UiButtonVariant.Primary } })

    expect(wrapper.classes()).toEqual(expect.arrayContaining(['ui-btn', 'ui-btn-primary']))
  })

  it('names a shortened label in full through its hint, as accessible name and tooltip', () => {
    const hinted = mountWithKit(UiButton, { props: { hint: 'Download PDF' }, slots: { default: 'PDF' } })
    const plain = mountWithKit(UiButton, { slots: { default: 'PDF' } })

    expect(hinted.attributes('aria-label')).toBe('Download PDF')
    expect(hinted.attributes('title')).toBe('Download PDF')
    expect(hinted.text()).toBe('PDF')
    expect(plain.attributes('aria-label')).toBeUndefined()
    expect(plain.attributes('title')).toBeUndefined()
  })
})
