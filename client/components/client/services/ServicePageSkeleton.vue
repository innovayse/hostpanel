<template>
  <UiBlock class="flex flex-col gap-4 sm:gap-6" role="status" :aria-label="$t('ui.loading')" data-testid="service-skeleton">
    <UiCard padding="none" class="rounded-[var(--rd-r-lg)] p-4 sm:p-7">
      <UiBlock class="flex items-center gap-4">
        <UiBlock :class="[SHIMMER, 'h-14 w-14 rounded-[var(--rd-r-lg)]']" />
        <UiBlock class="flex flex-1 flex-col gap-2">
          <UiBlock :class="[SHIMMER, 'h-7 w-56 max-w-full rounded-control']" />
          <UiBlock :class="[SHIMMER, 'h-4 w-80 max-w-full rounded']" />
        </UiBlock>
      </UiBlock>
      <UiBlock class="mt-6 grid grid-cols-2 gap-4 border-t border-rd-line pt-5 lg:grid-cols-4">
        <UiBlock v-for="index in 4" :key="`fact-${index}`" class="flex flex-col gap-2">
          <UiBlock :class="[SHIMMER, 'h-3 w-20 rounded']" />
          <UiBlock :class="[SHIMMER, 'h-6 w-32 max-w-full rounded-control']" />
        </UiBlock>
      </UiBlock>
    </UiCard>
    <UiBlock class="flex gap-2 border-b border-rd-line pb-2">
      <UiBlock v-for="index in 4" :key="`tab-${index}`" :class="[SHIMMER, 'h-8 w-24 rounded-control']" />
    </UiBlock>
    <UiBlock class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <UiBlock v-for="index in 4" :key="`kpi-${index}`" :class="[SHIMMER, 'h-36 rounded-[var(--rd-r-lg)]']" />
    </UiBlock>
    <UiBlock class="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-4">
      <UiBlock v-for="index in 8" :key="`tool-${index}`" :class="[SHIMMER, 'h-28 rounded-[var(--rd-r-lg)]']" />
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServicePageSkeleton. The service page while it loads, in the shape it will take: the hero with its facts, the tab row,
 * the metric tiles and the tools grid, each a placeholder with a light sweeping across it (a gentle pulse when the reader
 * asked for less motion), so the page arrives without a jump.
 */

/** Look of every placeholder: the track colour with a sweeping sheen. */
const SHIMMER = 'shimmer bg-rd-surface-3'
</script>

<style scoped>
.shimmer {
  position: relative;
  overflow: hidden;
}

.shimmer::after {
  content: '';
  position: absolute;
  inset: 0;
  transform: translateX(-100%);
  background: linear-gradient(90deg, transparent, var(--surface-sheen), transparent);
  animation: rd-shimmer 1.4s ease-in-out infinite;
}

@media (prefers-reduced-motion: reduce) {
  .shimmer::after {
    animation: none;
  }

  .shimmer {
    animation: pulse 2s ease-in-out infinite;
  }
}
</style>
