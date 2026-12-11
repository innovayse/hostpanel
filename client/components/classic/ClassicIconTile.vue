<template>
  <UiStack align="center" justify="center" gap="none" class="h-11 w-11 shrink-0 rounded-xl bg-rd-accent-soft text-rd-accent" data-testid="classic-icon-tile">
    <Icon :name="icon" class="text-2xl" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicIconTile. A square icon mark on the redesigned tokens: the soft accent tint with the icon
 * in the accent colour. No border, no glow, no per-item colour.
 */

/** Props of ClassicIconTile. */
interface Props {
  /** Nuxt Icon name, e.g. `mdi:lock-check`. */
  icon: string
}

defineProps<Props>()
</script>
