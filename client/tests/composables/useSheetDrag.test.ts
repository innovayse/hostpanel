/**
 * Unit tests for useSheetDrag: the release rule, the flick speed and a full drag that closes or springs back.
 */
import { describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { SHEET_CLOSE_RATIO, SHEET_FLICK_VELOCITY, flickVelocity, releaseCloses, useSheetDrag } from '~/composables/useSheetDrag'

/**
 * Builds a pointer event the handlers read.
 *
 * @param target Element under the pointer.
 * @param clientY Vertical position.
 * @param timeStamp Time stamp, in milliseconds.
 * @returns The event.
 */
const pointer = (target: Element, clientY: number, timeStamp: number): PointerEvent =>
  ({ target, clientY, timeStamp, pointerId: 1, pointerType: 'touch', button: 0 }) as unknown as PointerEvent

/**
 * Makes a sheet panel of a given height with a drag bound to it.
 *
 * @returns The panel, the drag and the close spy.
 */
const setup = () => {
  const panel = document.createElement('div')
  Object.defineProperty(panel, 'offsetHeight', { value: 400 })
  document.body.appendChild(panel)
  const close = vi.fn()
  const drag = useSheetDrag({ panel: ref(panel), enabled: ref(true), close })
  return { panel, drag, close }
}

describe('useSheetDrag', () => {
  it('closes past the distance ratio or on a fast flick, and never upwards', () => {
    expect(releaseCloses(400 * SHEET_CLOSE_RATIO, 0, 400)).toBe(true)
    expect(releaseCloses(10, SHEET_FLICK_VELOCITY, 400)).toBe(true)
    expect(releaseCloses(10, 0, 400)).toBe(false)
    expect(releaseCloses(0, 5, 400)).toBe(false)
  })

  it('measures the downward speed between the first and last samples', () => {
    expect(flickVelocity([{ y: 0, t: 0 }, { y: 50, t: 100 }])).toBe(0.5)
    expect(flickVelocity([{ y: 0, t: 0 }])).toBe(0)
  })

  it('closes a sheet dragged far enough down', () => {
    const { panel, drag, close } = setup()

    drag.onPointerdown(pointer(panel, 0, 0))
    drag.onPointermove(pointer(panel, 200, 1000))
    expect(drag.dragging.value).toBe(true)
    drag.onPointerup(pointer(panel, 200, 1000))

    expect(close).toHaveBeenCalledOnce()
  })

  it('springs back from a short slow drag', () => {
    const { panel, drag, close } = setup()

    drag.onPointerdown(pointer(panel, 0, 0))
    drag.onPointermove(pointer(panel, 20, 1000))
    drag.onPointerup(pointer(panel, 20, 1000))

    expect(close).not.toHaveBeenCalled()
    expect(panel.style.transform).toBe('')
  })
})
