<template>
  <UiBlock class="plugin-steps relative overflow-hidden rounded-xl border border-rd-line bg-rd-surface-2/50" data-testid="plugin-chat-steps-box">
    <!-- While a step runs, a soft light sweeps across the box, so a long build reads as work in progress. -->
    <UiBlock v-if="running" as="span" class="plugin-steps-sweep pointer-events-none absolute inset-0" aria-hidden="true" />
    <UiButton
      :variant="UiButtonVariant.Ghost"
      class="relative !flex min-h-11 w-full !justify-start gap-2 !rounded-xl !px-3 !py-2 sm:min-h-9"
      :aria-expanded="open"
      data-testid="plugin-chat-steps-toggle"
      @click="chosen = !open"
    >
      <UiBlock as="span" :class="['grid size-[18px] shrink-0 place-items-center rounded-full', MARK_CLASSES[overall]]" aria-hidden="true">
        <component :is="STEP_ICONS[overall]" v-if="STEP_ICONS[overall]" :size="11" :stroke-width="3" />
      </UiBlock>
      <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="min-w-0 flex-1 text-left font-medium tabular-nums" data-testid="plugin-chat-steps-count">{{ $t('plugins.chatStepsCount', { done, total: steps.length }) }}</UiText>
      <ChevronDown :size="14" :class="['shrink-0 text-rd-faint transition-transform duration-base', open ? 'rotate-180' : '']" aria-hidden="true" />
    </UiButton>
    <UiStack v-show="open" :as="UiStackTag.Ul" :gap="UiGap.Xs" class="relative px-3 pb-2.5" data-testid="plugin-chat-steps">
      <UiStack
        v-for="step in steps"
        :key="step.key"
        :as="UiStackTag.Li"
        :direction="UiDirection.Row"
        :gap="UiGap.Sm"
        :align="UiCrossAlign.Start"
        :class="['plugin-step py-0.5', ROW_CLASSES[step.state]]"
        :data-state="step.state"
        data-testid="plugin-chat-step"
      >
        <UiBlock as="span" :class="['grid size-[18px] shrink-0 place-items-center rounded-full', MARK_CLASSES[step.state]]" aria-hidden="true">
          <component :is="STEP_ICONS[step.state]" v-if="STEP_ICONS[step.state]" :size="11" :stroke-width="3" class="plugin-step-icon" />
        </UiBlock>
        <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" :class="['min-w-0 break-words', LABEL_CLASSES[step.state]]">{{ step.label }}</UiText>
        <UiText v-if="step.state === PluginChatStepState.Stopped" :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" data-testid="plugin-chat-step-stopped">{{ $t('plugins.chatStepStopped') }}</UiText>
      </UiStack>
    </UiStack>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * PluginChatSteps: the steps a plugin's reply reports, drawn as a quiet group under one line that says how many are done.
 * The list is open while there is something to follow or a step that did not end well, and folds to that line once every
 * step is done, so an old reply stays short; the reader opens or folds it with the line, and their choice stays.
 *
 * A finished step pops a green tick into place, the running one has a spinning ring and a bold label, a failed one a red
 * cross and a stopped one a muted slash. While a step runs a soft light sweeps the box. Every motion stands still for
 * readers who ask for reduced motion.
 */
import { UiButtonVariant, UiCrossAlign, UiDirection, UiGap, UiStackTag, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'
import type { Component } from 'vue'
import { Check, ChevronDown, CircleSlash, X } from 'lucide-vue-next'
import type { PluginChatStep } from '~/types/pluginchatstep'
import { PluginChatStepState } from '~/types/pluginchatstepstate'

/** Props of PluginChatSteps. */
interface Props {
  /** The reply's steps, in the order they first arrived. */
  steps: readonly PluginChatStep[]
}

/** The props. */
const props = defineProps<Props>()

/** The icon inside each state's mark; the running mark is a spinning ring with no icon. */
const STEP_ICONS: Readonly<Record<PluginChatStepState, Component | null>> = {
  [PluginChatStepState.Running]: null,
  [PluginChatStepState.Done]: Check,
  [PluginChatStepState.Failed]: X,
  [PluginChatStepState.Stopped]: CircleSlash,
}

/** The round mark of each state, light and dark. */
const MARK_CLASSES: Readonly<Record<PluginChatStepState, string>> = {
  [PluginChatStepState.Running]: 'animate-spin border-2 border-rd-accent/20 border-t-rd-accent motion-reduce:animate-none',
  [PluginChatStepState.Done]: 'plugin-step-pop bg-rd-ok/12 text-rd-ok',
  [PluginChatStepState.Failed]: 'plugin-step-pop bg-rd-bad/12 text-rd-bad',
  [PluginChatStepState.Stopped]: 'bg-rd-surface-3 text-rd-faint',
}

/** The label colour of each state: the running step stands out. */
const LABEL_CLASSES: Readonly<Record<PluginChatStepState, string>> = {
  [PluginChatStepState.Running]: 'font-medium text-rd-text',
  [PluginChatStepState.Done]: 'text-rd-muted',
  [PluginChatStepState.Failed]: 'font-medium text-rd-bad',
  [PluginChatStepState.Stopped]: 'text-rd-faint',
}

/** The row of each state. */
const ROW_CLASSES: Readonly<Record<PluginChatStepState, string>> = {
  [PluginChatStepState.Running]: '',
  [PluginChatStepState.Done]: '',
  [PluginChatStepState.Failed]: '',
  [PluginChatStepState.Stopped]: 'opacity-80',
}

/** How many of the steps have finished. */
const done = computed(() => props.steps.filter(step => step.state === PluginChatStepState.Done).length)

/** Whether a step is running now. */
const running = computed(() => props.steps.some(step => step.state === PluginChatStepState.Running))

/** The state the group's line shows: what still runs first, then what did not end well. */
const overall = computed(() =>
  [PluginChatStepState.Running, PluginChatStepState.Failed, PluginChatStepState.Stopped]
    .find(state => props.steps.some(step => step.state === state)) ?? PluginChatStepState.Done)

/** What the reader chose with the group's line; null until they press it. */
const chosen = ref<boolean | null>(null)

/** Whether the list shows. */
const open = computed(() => chosen.value ?? overall.value !== PluginChatStepState.Done)
</script>

<style scoped>
.plugin-step {
  animation: plugin-step-in 0.35s var(--ease-out) both;
}

.plugin-step-pop {
  animation: plugin-step-pop 0.45s var(--ease-spring) both;
}

.plugin-steps-sweep {
  background: linear-gradient(100deg, transparent 20%, color-mix(in srgb, var(--rd-primary) 10%, transparent) 50%, transparent 80%);
  background-size: 220% 100%;
  animation: plugin-steps-scan 1.8s linear infinite;
}

@keyframes plugin-step-in {
  from {
    opacity: 0;
    transform: translateX(-6px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-step-pop {
  0% {
    transform: scale(0.3);
  }

  60% {
    transform: scale(1.18);
  }

  100% {
    transform: scale(1);
  }
}

@keyframes plugin-steps-scan {
  from {
    background-position: 120% 0;
  }

  to {
    background-position: -120% 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-step,
  .plugin-step-pop,
  .plugin-steps-sweep {
    animation: none;
  }
}
</style>
