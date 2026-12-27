/**
 * Unit tests for UiPopover: opening from the trigger slot, closing on Escape and on an outside
 * click, the panel class supplied by the screen, and the panel hanging from the trigger's edge.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { h, nextTick } from 'vue'
import { mount } from '@vue/test-utils'
import type { VueWrapper } from '@vue/test-utils'
import UiPopover from '~/components/ui/UiPopover.vue'
import { UiMenuAlign } from '~/utils/ui/enums'

/** Every popover mounted by the current test, unmounted afterwards so its document listeners go too. */
const mounted: VueWrapper[] = []

/**
 * Mounts a popover whose open state is bound the way a screen binds it.
 *
 * @param open Initial open state.
 * @param panelClass Width classes of the panel.
 * @param align Edge of the trigger the panel lines up with, when the test sets one.
 * @returns The wrapper of the popover.
 */
const mountPopover = (open: boolean, panelClass = '', align?: UiMenuAlign): VueWrapper => {
  const wrapper = mount(UiPopover, {
    props: {
      modelValue: open,
      panelClass,
      ...(align ? { align } : {}),
      'onUpdate:modelValue': (value: boolean) => wrapperProps.set(value),
    },
    slots: {
      trigger: ({ toggle }: { toggle: () => void }) => h('button', { 'data-testid': 'trigger', onClick: toggle }, 'Open'),
      default: () => h('span', { 'data-testid': 'body' }, 'Menu body'),
    },
    attachTo: document.body,
    global: { stubs: { teleport: true } },
  })
  mounted.push(wrapper)
  return wrapper
}

/** Records the last value the popover asked its owner to hold. */
const wrapperProps = {
  last: undefined as boolean | undefined,
  /**
   * Stores the requested value.
   *
   * @param value The open state the popover emitted.
   */
  set(value: boolean) {
    this.last = value
  },
}

describe('UiPopover', () => {
  afterEach(() => {
    mounted.splice(0).forEach((wrapper) => wrapper.unmount())
    vi.restoreAllMocks()
  })

  it('renders no panel while closed', () => {
    const wrapper = mountPopover(false)

    expect(wrapper.find('[data-testid="ui-popover-panel"]').exists()).toBe(false)
  })

  it('renders the panel body as a menu while open, with the screen width classes', () => {
    const wrapper = mountPopover(true, 'w-72')
    const panel = wrapper.find('[data-testid="ui-popover-panel"]')

    expect(panel.attributes('role')).toBe('menu')
    expect(panel.classes()).toEqual(expect.arrayContaining(['w-72', 'rounded-[var(--rd-r-lg)]']))
    expect(panel.text()).toContain('Menu body')
  })

  it('places the panel fixed under the trigger, right-aligned and capped to the viewport, by default', async () => {
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ left: 500, right: 600, top: 10, bottom: 40, width: 100, height: 30, x: 500, y: 10, toJSON: () => ({}) } as DOMRect)
    const wrapper = mountPopover(true, 'w-72')
    await nextTick()
    await nextTick()
    const panel = wrapper.find('[data-testid="ui-popover-panel"]')

    expect(panel.classes()).toEqual(expect.arrayContaining(['fixed', 'max-w-[calc(100vw-2rem)]']))
    expect(panel.attributes('style')).toContain('top:')
    expect(panel.attributes('style')).toContain('right:')
    expect(panel.attributes('style')).not.toContain('left:')
  })

  it('lines the panel up with the left edge of the trigger when aligned to the start', async () => {
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ left: 500, right: 600, top: 10, bottom: 40, width: 100, height: 30, x: 500, y: 10, toJSON: () => ({}) } as DOMRect)
    vi.spyOn(document.documentElement, 'clientWidth', 'get').mockReturnValue(1280)
    const wrapper = mountPopover(true, 'w-72', UiMenuAlign.Start)
    await nextTick()
    await nextTick()
    const panel = wrapper.find('[data-testid="ui-popover-panel"]')

    expect(panel.attributes('style')).toContain('left:')
    expect(panel.attributes('style')).not.toContain('right:')
  })

  it('asks to open when the trigger toggles', async () => {
    wrapperProps.last = undefined
    const wrapper = mountPopover(false)

    await wrapper.find('[data-testid="trigger"]').trigger('click')

    expect(wrapperProps.last).toBe(true)
  })

  it('asks to close on Escape', () => {
    wrapperProps.last = undefined
    mountPopover(true)

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))

    expect(wrapperProps.last).toBe(false)
  })

  it('asks to close on a click outside, but not on a click inside', async () => {
    wrapperProps.last = undefined
    const wrapper = mountPopover(true)

    await wrapper.find('[data-testid="body"]').trigger('click')
    expect(wrapperProps.last).toBeUndefined()

    document.body.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    expect(wrapperProps.last).toBe(false)
  })

  it('takes the focus to the first row, moves it with the keys and returns it to the trigger', async () => {
    const wrapper = mount(UiPopover, {
      props: { modelValue: false },
      slots: {
        trigger: () => h('button', { 'data-testid': 'trigger' }, 'Open'),
        default: () => ['first', 'second'].map(id => h('button', { 'role': 'menuitem', 'data-testid': id }, id)),
      },
      attachTo: document.body,
      global: { stubs: { teleport: true } },
    })
    mounted.push(wrapper)
    const focused = (): string | undefined => (document.activeElement as HTMLElement).dataset.testid

    await wrapper.setProps({ modelValue: true })
    await nextTick()
    await nextTick()
    expect(focused()).toBe('first')

    const panel = wrapper.get('[data-testid="ui-popover-panel"]')
    await panel.trigger('keydown', { key: 'ArrowDown' })
    expect(focused()).toBe('second')
    await panel.trigger('keydown', { key: 'ArrowDown' })
    expect(focused()).toBe('first')
    await panel.trigger('keydown', { key: 'End' })
    expect(focused()).toBe('second')

    await wrapper.setProps({ modelValue: false })
    expect(focused()).toBe('trigger')
  })

  it('gives the focus back to the trigger before a chosen row acts', async () => {
    let atChoice: string | undefined
    const wrapper = mount(UiPopover, {
      props: { modelValue: true },
      slots: {
        trigger: () => h('button', { 'data-testid': 'trigger' }, 'Open'),
        default: () => h('button', { role: 'menuitem', onClick: () => { atChoice = (document.activeElement as HTMLElement).dataset.testid } }, 'Row'),
      },
      attachTo: document.body,
      global: { stubs: { teleport: true } },
    })
    mounted.push(wrapper)

    await wrapper.get('[role="menuitem"]').trigger('click')

    expect(atChoice).toBe('trigger')
  })
})
