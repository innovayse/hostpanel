<template>
  <section class="relative isolate overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-3 shadow-[var(--rd-shadow-1)] sm:p-7" data-testid="client-hero-frame">
    <!-- Two slow drifting glows and a faint grid that fades out from the top right corner, as in the mockup's hero. -->
    <UiDecor class="right-0 -top-40 -z-10 h-80 w-[36rem] max-w-full sm:-right-32 sm:max-w-none rounded-full bg-rd-accent-soft blur-3xl animate-float-particle motion-reduce:animate-none" />
    <UiDecor class="right-16 top-6 -z-10 h-56 w-72 rounded-full bg-rd-info/15 blur-3xl animate-float-particle [animation-delay:-5s] motion-reduce:animate-none" />
    <UiDecor :class="GRID_CLASSES" />
    <UiDecor class="inset-x-0 top-0 h-px bg-gradient-brand opacity-70" />
    <div class="relative animate-slide-up motion-reduce:animate-none">
      <slot />
    </div>
  </section>
</template>

<script setup lang="ts">
/**
 * UiHeroFrame. The glowing band at the top of a redesigned client page: a framed surface with two soft brand glows that
 * drift slowly, a hairline grid fading out from the corner and a gradient edge on top. The content is the default slot
 * and slides into place without ever being transparent, so a held-back animation never hides the title.
 *
 * Decoration only: the glows and the grid are `UiDecor` layers, hidden from assistive technology and from the pointer.
 */

/** The faint grid behind the content, masked so it shows only near the top right corner. */
const GRID_CLASSES = [
  'inset-0 -z-10 opacity-60',
  '[background-image:linear-gradient(var(--rd-line)_1px,transparent_1px),linear-gradient(90deg,var(--rd-line)_1px,transparent_1px)]',
  '[background-size:32px_32px]',
  '[mask-image:radial-gradient(ellipse_at_85%_0%,#000_10%,transparent_60%)]',
].join(' ')
</script>
