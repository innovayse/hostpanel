<template>
  <NuxtLink
    :to="to"
    class="group flex flex-wrap items-center justify-between gap-x-3 gap-y-2 rounded-xl border border-transparent px-3 py-2.5 transition-[background-color,border-color,transform] duration-200 hover:border-rd-line hover:bg-rd-surface-2 active:scale-[0.99]"
    :data-testid="testid"
  >
    <slot />
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * One clickable row of a dashboard list (an invoice, a domain or a ticket) in the redesigned look: flat at rest, a quiet
 * surface and hairline when hovered, a small press when clicked; the content on the left and its status on the right,
 * laid out by the slot.
 */

/** Props of ClientDashboardListRow. */
interface Props {
  /** Route the row opens. */
  to: string
  /** `data-testid` of the row. */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  testid: undefined
})
</script>
