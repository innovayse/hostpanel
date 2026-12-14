<template>
  <div class="relative flex min-h-[420px] w-full flex-1 flex-col items-center overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface-2 p-3 sm:p-6">
    <div class="pointer-events-none absolute inset-0 opacity-70 [background-image:radial-gradient(var(--rd-line-strong)_1px,transparent_1px)] [background-size:22px_22px]" aria-hidden="true" />
    <div class="relative flex w-full flex-1 flex-col items-center">
      <slot />
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiDeviceStage: the backdrop a preview stands on, a rounded panel with a quiet dot grid drawn from the border token, so
 * the framed page reads as an object on a canvas in both colour modes. The content is centred; attributes fall through to
 * the root.
 */
</script>
