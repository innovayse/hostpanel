<template>
  <!--
    z-[60] rather than z-50: UiCookieBanner is a full-width bar fixed to the same
    corner at z-50, and being later in the document it took every click meant for
    this button until it was dismissed. The button stayed visible the whole time,
    which is the worst version of the problem: it looked live and was not.
  -->
  <div v-show="!navMenuOpen" ref="fabRef" class="fixed bottom-[calc(1.5rem+var(--cookie-banner-height,0px))] right-6 z-[60]" data-testid="floating-actions">

    <!-- Actions: stacked above the toggle, the nearest one first -->
    <Transition
      enter-active-class="transition-all duration-300 ease-out"
      leave-active-class="transition-all duration-200 ease-in"
      enter-from-class="opacity-0 translate-y-2"
      enter-to-class="opacity-100 translate-y-0"
      leave-from-class="opacity-100 translate-y-0"
      leave-to-class="opacity-0 translate-y-2"
    >
      <ul
        v-if="isOpen && hasActions"
        class="absolute bottom-full right-0 mb-3 flex max-h-[60vh] flex-col-reverse items-end gap-3 overflow-y-auto p-1"
        data-testid="floating-action-list"
      >
        <!-- Live chat -->
        <li v-if="liveChatEnabled">
          <button
            type="button"
            data-testid="floating-live-chat"
            :class="FOCUS_RING"
            class="group flex items-center gap-2 rounded-full"
            @click.stop="openChat"
          >
            <span class="px-2.5 py-1 bg-rd-surface text-rd-text border border-rd-line shadow-[var(--rd-shadow-3)] text-xs font-medium rounded-[var(--rd-r-sm)] whitespace-nowrap">
              {{ $t('contact.info.quickConnect.liveChat') }}
            </span>
            <span class="size-11 sm:size-10 rd-btn-brand rounded-full flex items-center justify-center group-hover:scale-110 transition-transform duration-200">
              <MessageSquare :size="18" :stroke-width="2" />
            </span>
          </button>
        </li>

        <!-- The operator's own contact channels, in their order -->
        <li v-for="(channel, index) in channels" :key="`${index}-${channel.url}`">
          <a
            :href="channel.url"
            :target="channel.external ? '_blank' : undefined"
            :rel="channel.external ? 'noopener noreferrer' : undefined"
            :title="channel.hint || undefined"
            :data-testid="`floating-channel-${index}`"
            :class="FOCUS_RING"
            class="group flex items-center gap-2 rounded-full"
          >
            <span class="px-2.5 py-1 bg-rd-surface text-rd-text border border-rd-line shadow-[var(--rd-shadow-3)] text-xs font-medium rounded-[var(--rd-r-sm)] whitespace-nowrap">
              {{ channel.label }}
            </span>
            <span v-if="channel.hint" class="sr-only">{{ channel.hint }}</span>
            <span class="size-11 sm:size-10 rd-btn-brand rounded-full flex items-center justify-center group-hover:scale-110 transition-transform duration-200">
              <component :is="CONTACT_CHANNEL_ICON_COMPONENTS[channel.icon]" :size="18" :stroke-width="2" aria-hidden="true" />
            </span>
          </a>
        </li>
      </ul>
    </Transition>

    <!-- Main toggle button -->
    <button
      type="button"
      data-testid="floating-toggle"
      class="relative w-12 h-12 rounded-full flex items-center justify-center shadow-[var(--rd-shadow-3)] transition-all duration-300 hover:scale-110 animate-reveal-up motion-reduce:animate-none"
      :class="[FOCUS_RING, isOpen ? 'bg-rd-surface-3 text-rd-text rotate-45' : 'rd-btn-brand', revealDelay(800)]"
      :aria-expanded="isOpen"
      :aria-label="$t('contact.info.quickConnect.toggle')"
      @click="isOpen = !isOpen"
    >
      <span v-if="!isOpen" class="absolute inset-0 rounded-full bg-rd-accent animate-ping opacity-25" />
      <MessageCircle :size="26" :stroke-width="2" class="relative transition-transform duration-300" :class="isOpen ? 'rotate-[-45deg]' : ''" />
    </button>

  </div>
</template>

<script setup lang="ts">
/**
 * FloatingActions (`UiFloatingActions`): the floating contact button that opens a stack of actions
 * (live chat, then the operator's contact channels) above the bottom-right corner.
 *
 * The channels come from the operator's `portal.contact.channels` list rather than being baked in, so a
 * self-hosted install shows its own contacts and the host names no service: each entry is a label, a
 * generic icon and an address. Escape or a click
 * outside closes the stack.
 */

import { revealDelay } from '~/utils/reveal'
import { PortalSettingKey } from '~/constants/portalSettingKey'
import { useContactDetails } from '~/composables/useContactDetails'
import { NAV_MENU_OPEN_STATE } from '~/constants/navMenu'
import { CONTACT_CHANNEL_ICON_COMPONENTS } from '~/utils/contactChannelIcon'
import { ChatProvider } from '~/types/chatprovider'
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { MessageCircle, MessageSquare } from 'lucide-vue-next'
import { FOCUS_RING } from '~/utils/ui/tones'

/** The root element, used to detect outside clicks. */
const fabRef = ref<HTMLElement | null>(null)

/** Whether the fan is open. */
const isOpen = ref(false)

/** Whether the site's narrow-screen menu sheet is open; the button hides so it never covers the sheet. */
const navMenuOpen = useState<boolean>(NAV_MENU_OPEN_STATE, () => false)

/**
 * Closes the fan when a click lands outside the component.
 *
 * @param event The document click.
 */
const handleOutsideClick = (event: MouseEvent): void => {
  if (fabRef.value && !fabRef.value.contains(event.target as Node)) {
    isOpen.value = false
  }
}

/**
 * Escape closes the fan, the keyboard equivalent of clicking away from it.
 *
 * @param event The document key press.
 */
const handleEscape = (event: KeyboardEvent): void => {
  if (event.key === 'Escape') {
    isOpen.value = false
  }
}

onMounted(() => {
  document.addEventListener('click', handleOutsideClick)
  document.addEventListener('keydown', handleEscape)
})
onUnmounted(() => {
  document.removeEventListener('click', handleOutsideClick)
  document.removeEventListener('keydown', handleEscape)
})

/** Reads an operator setting, falling back to its environment value. */
const { get: getPortalSetting } = usePortalSettings()

/** The operator's contact channels; empty hides them. */
const { channels } = useContactDetails()

/** Chat provider from configuration; empty hides the chat bubble. */
const chatProvider = computed(() => getPortalSetting(PortalSettingKey.ChatProvider, 'portalChatProvider'))

/**
 * Whether to offer the live chat action.
 *
 * Every {@link ChatProvider} value is accepted, the one the setting has been seeded with since
 * the first release included: existing installs have it stored, and refusing it would switch
 * the widget off for every one of them on upgrade.
 */
const liveChatEnabled = computed(() =>
  Object.values<string>(ChatProvider).includes(chatProvider.value.toLowerCase()))

/** Whether the stack has anything to offer; with nothing, the toggle opens an empty stack that is not drawn. */
const hasActions = computed(() => liveChatEnabled.value || channels.value.length > 0)

/**
 * Opens the live chat widget.
 *
 * The widget is started by the loader in app.vue and exposes itself on the window; `openLiveChat`
 * knows which global that is. It reports back rather than failing silently, and a failure is
 * logged: a visitor clicking a chat button that does nothing has no way to tell that anything
 * went wrong, and neither did anyone reading the console.
 */
const openChat = (): void => {
  isOpen.value = false
  if (!import.meta.client) {
    return
  }

  if (!openLiveChat(window)) {
    console.warn('[live chat] widget is not running; the SDK has not started it yet')
  }
}
</script>
