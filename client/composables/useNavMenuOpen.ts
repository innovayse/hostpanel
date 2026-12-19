/**
 * Open state of the site's narrow-screen navigation menu, shared across components.
 *
 * The header opens and closes the menu; floating page controls (the chat button) read it to step
 * aside while the menu sheet covers the bottom of the screen.
 *
 * @module composables/useNavMenuOpen
 */

import type { Ref } from 'vue'

/**
 * Whether the narrow-screen navigation menu is open.
 *
 * @returns A shared reactive flag, false on every new page load.
 */
export const useNavMenuOpen = (): Ref<boolean> => useState<boolean>('nav-menu-open', () => false)
