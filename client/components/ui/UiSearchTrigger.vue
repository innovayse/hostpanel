<template>
  <button
    type="button"
    class="group flex h-10 w-full items-center gap-2.5 rounded-xl border border-rd-line bg-rd-surface px-3 text-left text-rd-faint transition duration-200 hover:border-rd-line-strong hover:shadow-[var(--rd-shadow-1)]"
    :class="FOCUS_RING"
    :aria-label="label"
    :data-testid="testid"
  >
    <Search :size="17" :stroke-width="1.9" class="shrink-0 transition-colors group-hover:text-rd-accent" aria-hidden="true" />
    <span class="min-w-0 flex-1 truncate text-[13px]">{{ placeholder }}</span>
    <kbd v-if="shortcut" class="rd-kbd hidden lg:inline">{{ shortcut }}</kbd>
  </button>
</template>

<script setup lang="ts">
/**
 * UiSearchTrigger: a button drawn as a search field (icon, placeholder, key hint) that opens a search panel elsewhere,
 * the way a command palette is opened from a top bar. Clicks fall through to the root, so the caller listens to
 * `@click`.
 */
import { Search } from 'lucide-vue-next'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiSearchTrigger. */
interface Props {
  /** Accessible name of the button. */
  label: string
  /** The grey text inside the field. */
  placeholder: string
  /** The key hint on the right (`⌘K`); none when empty. */
  shortcut?: string
  /** `data-testid` of the button. */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  shortcut: '',
  testid: undefined,
})
</script>
