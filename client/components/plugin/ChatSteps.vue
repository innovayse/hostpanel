<template>
  <UiCard padding="none" class="plugin-steps relative mt-2 overflow-hidden px-3 py-2.5" data-testid="plugin-chat-steps-box">
    <!-- While a step runs, a soft light sweeps across the box, so a long build reads as work in progress. -->
    <UiBlock v-if="running" as="span" class="plugin-steps-sweep pointer-events-none absolute inset-0" aria-hidden="true" />
    <UiStack :as="UiStackTag.Ul" :gap="UiGap.Xs" class="relative" data-testid="plugin-chat-steps">
      <UiStack
        v-for="step in steps"
        :key="step.key"
        :as="UiStackTag.Li"
        :direction="UiDirection.Row"
        :gap="UiGap.Sm"
        :align="UiCrossAlign.Center"
        :class="['plugin-step min-h-6', ROW_CLASSES[step.state]]"
        :data-state="step.state"
        data-testid="plugin-chat-step"
      >
        <UiBlock as="span" :class="['grid size-[18px] shrink-0 place-items-center rounded-full', MARK_CLASSES[step.state]]" aria-hidden="true">
          <component :is="STEP_ICONS[step.state]" v-if="STEP_ICONS[step.state]" :size="11" :stroke-width="3" class="plugin-step-icon" />
        </UiBlock>
        <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" :class="LABEL_CLASSES[step.state]">{{ step.label }}</UiText>
        <UiText v-if="step.state === PluginChatStepState.Stopped" :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" data-testid="plugin-chat-step-stopped">{{ $t('plugins.chatStepStopped') }}</UiText>
      </UiStack>
    </UiStack>
    <UiBlock class="relative mt-2.5 flex items-center gap-2.5">
      <UiProgress :value="share" :label="$t('plugins.chatStepsCount', { done, total: steps.length })" class="min-w-0 flex-1" aria-hidden="true" />
      <UiText :as="UiTextTag.P" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="shrink-0 tabular-nums" data-testid="plugin-chat-steps-count">{{ $t('plugins.chatStepsCount', { done, total: steps.length }) }}</UiText>
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginChatSteps: the steps a plugin's reply reports, drawn as a small live checklist. A finished step pops a green tick
 * into place, the running one has a spinning ring and a bold label, a failed one a red cross and a stopped one a muted
 * slash. A thin bar under the list fills as steps finish, and while a step runs a soft light sweeps the box. Every motion
 * stands still for readers who ask for reduced motion.
 */
import { UiCrossAlign, UiDirection, UiGap, UiStackTag, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'
import type { Component } from 'vue'
import { Check, CircleSlash, X } from 'lucide-vue-next'
import type { PluginChatStep } from '~/types/pluginchatstep'
import { PluginChatStepState } from '~/types/pluginchatstepstate'

/** Props of PluginChatSteps. */
interface Props {
  /** The reply's steps, in the order they first arrived. */
  steps: readonly PluginChatStep[]
}

/** The props. */
const props = defineProps<Props>()

/** The whole bar, in percent. */
const FULL = 100

/** The icon inside each state's mark; the running mark is a spinning ring with no icon. */
const STEP_ICONS: Readonly<Record<PluginChatStepState, Component | null>> = {
  [PluginChatStepState.Running]: null,
  [PluginChatStepState.Done]: Check,
  [PluginChatStepState.Failed]: X,
  [PluginChatStepState.Stopped]: CircleSlash,
}

/** The round mark of each state, light and dark. */
const MARK_CLASSES: Readonly<Record<PluginChatStepState, string>> = {
  [PluginChatStepState.Running]: 'animate-spin border-2 border-primary-500/20 border-t-primary-500 motion-reduce:animate-none',
  [PluginChatStepState.Done]: 'plugin-step-pop bg-tint-green text-status-green',
  [PluginChatStepState.Failed]: 'plugin-step-pop bg-tint-red text-status-red',
  [PluginChatStepState.Stopped]: 'bg-surface-hover text-text-muted',
}

/** The label colour of each state: the running step stands out. */
const LABEL_CLASSES: Readonly<Record<PluginChatStepState, string>> = {
  [PluginChatStepState.Running]: 'font-medium text-text-primary',
  [PluginChatStepState.Done]: 'text-text-secondary',
  [PluginChatStepState.Failed]: 'font-medium text-status-red',
  [PluginChatStepState.Stopped]: 'text-text-muted',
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

/** The share of finished steps, in percent. */
const share = computed(() => (props.steps.length === 0 ? 0 : Math.round((done.value / props.steps.length) * FULL)))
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
