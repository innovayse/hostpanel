<template>
  <UiStack
    :direction="UiDirection.Row"
    :gap="UiGap.Sm"
    :align="UiCrossAlign.Center"
    class="w-fit max-w-full rounded-xl border border-rd-accent/30 bg-rd-accent/5 px-2.5 py-1.5"
    role="status"
    data-testid="plugin-chat-progress"
  >
    <UiText :as="UiTextTag.Span" :size="UiTextSize.Sm" class="plugin-progress-text min-w-0 font-medium" data-testid="plugin-chat-status">{{ text }}</UiText>
    <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="shrink-0 tabular-nums" aria-hidden="true" data-testid="plugin-chat-elapsed">{{ elapsed }}</UiText>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatProgress: the live sign that a reply is on its way: what the assistant does now, in a soft moving shine, and
 * the time since the reply began.
 *
 * A status region, so a screen reader hears each stage once; the time is left out of what it hears. The shine stands
 * still for readers who ask for reduced motion.
 */
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { UiCrossAlign, UiDirection, UiGap, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'

/** Props of PluginChatProgress. */
interface Props {
  /** What the assistant does now. */
  text: string
  /** When the reply began, in milliseconds since the epoch. */
  since: number
}

/** The props. */
const props = defineProps<Props>()

/** The current moment, in milliseconds since the epoch, moved once a second. */
const now = ref(Date.now())

/** The timer that moves the time. */
let tick: ReturnType<typeof setInterval> | undefined

/** The time since the reply began, as m:ss. */
const elapsed = computed(() => {
  const seconds = Math.max(0, Math.floor((now.value - props.since) / 1000))
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`
})

onMounted(() => {
  tick = setInterval(() => {
    now.value = Date.now()
  }, 1000)
})

onBeforeUnmount(() => {
  clearInterval(tick)
})
</script>

<style scoped>
.plugin-progress-text {
  background: linear-gradient(90deg, var(--rd-muted) 0%, var(--rd-text) 50%, var(--rd-muted) 100%);
  background-size: 200% 100%;
  background-clip: text;
  -webkit-background-clip: text;
  color: transparent;
  animation: plugin-progress-shine 2.2s linear infinite;
}

@keyframes plugin-progress-shine {
  from {
    background-position: 100% 0;
  }

  to {
    background-position: -100% 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-progress-text {
    color: var(--rd-muted);
    background: none;
    animation: none;
  }
}
</style>
