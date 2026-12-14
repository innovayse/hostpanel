<template>
  <div class="relative flex w-full flex-1 flex-col overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-3)] transition-[max-width] duration-slow ease-[var(--rd-ease)]">
    <div class="flex h-7 shrink-0 items-center gap-1.5 border-b border-rd-line bg-rd-surface-2 px-3" aria-hidden="true">
      <span v-for="dot in DOTS" :key="dot" class="size-2 rounded-full bg-rd-line-strong" />
    </div>
    <div class="relative min-h-[392px] flex-1">
      <slot />
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiDeviceFrame: a window around previewed content, with a slim title bar of three dots, a deep shadow and a
 * positioned body the content fills (a frame drawn `absolute inset-0`). The caller sets the width step through `class`
 * (a desktop or a phone width); a change of width glides with the slow motion token.
 */

/** The three dots of the title bar, as keys. */
const DOTS: readonly number[] = [1, 2, 3]
</script>
