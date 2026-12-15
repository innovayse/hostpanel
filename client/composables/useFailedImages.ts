/**
 * Reports the images of a server-rendered element that failed to load before hydration.
 *
 * The server sends the images in the page, so one can fail before Vue attaches its `error` listener, and that
 * event is lost. An image already settled at mount is decoded, which rejects exactly when it did not load; an
 * image still loading is left to the component's own `error` listener.
 *
 * @module composables/useFailedImages
 */

import { onMounted } from 'vue'
import type { Ref } from 'vue'

/**
 * Checks, once at mount, every image under an element.
 *
 * @param root The element holding the images; null when it is not rendered.
 * @param onFailed Called with each image that had already failed.
 */
export const useFailedImages = (root: Readonly<Ref<HTMLElement | null>>, onFailed: (image: HTMLImageElement) => void): void => {
  onMounted(() => {
    for (const image of root.value?.querySelectorAll('img') ?? []) {
      if (image.complete) {
        image.decode().catch(() => onFailed(image))
      }
    }
  })
}
