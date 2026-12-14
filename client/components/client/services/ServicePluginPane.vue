<template>
  <UiBlock as="section" class="plugin-pane relative rounded-[var(--rd-r-lg)] p-px" data-testid="service-plugin-pane">
    <UiBlock class="relative overflow-hidden rounded-[calc(var(--radius-panel)-1px)] bg-rd-surface">
      <UiBlock as="span" class="pointer-events-none absolute -right-16 -top-16 h-48 w-48 rounded-full bg-rd-info/15 blur-3xl" aria-hidden="true" />
      <UiBlock as="header" class="relative flex flex-wrap items-center gap-3 border-b border-rd-line px-5 py-4">
        <UiBlock as="span" class="grid h-9 w-9 place-items-center rounded-control bg-gradient-brand text-on-brand shadow-glow-primary">
          <Sparkles :size="18" :stroke-width="2" />
        </UiBlock>
        <UiHeading :level="2" size="bare" class="min-w-0 flex-1 truncate text-base font-semibold text-rd-text">{{ title }}</UiHeading>
        <UiBlock as="span" class="rounded-pill border border-rd-info/30 bg-rd-info/10 px-2.5 py-0.5 text-xs font-medium text-rd-accent">
          {{ $t('rdService.plugin.badge') }}
        </UiBlock>
      </UiBlock>
      <UiBlock class="relative p-4 sm:p-5">
        <slot />
      </UiBlock>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServicePluginPane. The frame of a tab a plugin adds to the service page, so it reads as part of the page and still
 * stands out: a slowly turning brand-gradient border, a soft glow, a sparkle tile with the tab's title and an
 * "add-on" pill. The plugin's own widget renders in the default slot, isolated as before; this frame only draws around it.
 */
import { Sparkles } from 'lucide-vue-next'

/** Props of ServicePluginPane. */
interface Props {
  /** The tab's title, as the plugin names it (its id when it has none). */
  title: string
}

defineProps<Props>()
</script>

<style scoped>
.plugin-pane {
  background: conic-gradient(
    from var(--pane-angle, 0deg),
    color-mix(in srgb, var(--rd-primary) 70%, transparent),
    color-mix(in srgb, var(--rd-grad-to) 70%, transparent),
    color-mix(in srgb, var(--rd-primary) 15%, transparent),
    color-mix(in srgb, var(--rd-primary) 70%, transparent)
  );
  box-shadow: 0 18px 40px -24px color-mix(in srgb, var(--rd-grad-to) 55%, transparent);
  animation: pane-turn 8s linear infinite;
}

@property --pane-angle {
  syntax: '<angle>';
  inherits: false;
  initial-value: 0deg;
}

@keyframes pane-turn {
  to {
    --pane-angle: 360deg;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-pane {
    animation: none;
  }
}
</style>
