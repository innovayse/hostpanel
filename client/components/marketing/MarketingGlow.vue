<template>
  <UiDecor class="marketing-glow inset-0 -z-10 overflow-hidden">
    <UiDecor v-if="grid" class="rd-grid-bg" />
    <UiDecor class="marketing-glow-a" />
    <UiDecor class="marketing-glow-b" />
  </UiDecor>
</template>

<script setup lang="ts">
/**
 * MarketingGlow: the decorative backdrop of a public band (a hero, the footer call to action): two soft brand glows
 * that drift slowly and, optionally, the faded grid of the client area's hero in one corner. Purely ornamental: it is
 * absolutely positioned behind its positioned parent (give the parent `relative isolate overflow-hidden`), takes no
 * pointer events and is hidden from assistive technology. The glows stand still for a reader who asked for less motion.
 */

/** Props of MarketingGlow. */
interface Props {
  /** Draws the faded grid in the top corner as well. */
  grid?: boolean
}

withDefaults(defineProps<Props>(), {
  grid: true,
})
</script>

<style scoped>
.marketing-glow-a {
  top: -35%;
  right: -12%;
  width: min(760px, 95vw);
  height: 560px;
  background: radial-gradient(closest-side, color-mix(in srgb, var(--rd-grad-to) 22%, transparent), transparent 70%);
  animation: rd-drift 14s ease-in-out infinite alternate;
}

.marketing-glow-b {
  top: -25%;
  left: -18%;
  width: min(680px, 95vw);
  height: 520px;
  background: radial-gradient(closest-side, color-mix(in srgb, var(--rd-grad-from) 20%, transparent), transparent 70%);
  animation: rd-drift 18s ease-in-out infinite alternate-reverse;
}

@media (prefers-reduced-motion: reduce) {
  .marketing-glow-a,
  .marketing-glow-b {
    animation: none;
  }
}
</style>
