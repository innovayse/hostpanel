<template>
  <UiHeroFrame>
    <UiPageHeader
      :title="title"
      :description="description"
      :icon="icon"
      :actions="actions"
      :back-to="backTo"
      :back-label="backLabel"
      :back-testid="backTestid"
      class="!mb-0"
    >
      <template v-if="eyebrow" #breadcrumbs>
        <span class="inline-flex items-center gap-2 rounded-pill border border-rd-line bg-rd-surface/70 px-3 py-1 text-xs font-semibold uppercase tracking-normal text-rd-accent backdrop-blur sm:tracking-wider" data-testid="client-hero-eyebrow">
          <UiLiveDot :tone="UiTone.Primary" />
          {{ eyebrow }}
        </span>
      </template>
    </UiPageHeader>

    <!-- The page's headline figures: two abreast on a phone, four from the large breakpoint. -->
    <div v-if="$slots.default" class="mt-3 grid grid-cols-2 gap-2 sm:mt-6 sm:gap-3 lg:grid-cols-4" data-testid="client-hero-metrics">
      <slot />
    </div>
  </UiHeroFrame>
</template>

<script setup lang="ts">
/**
 * UiPageHeroBand. The opening band of a redesigned client page: a small live eyebrow, the page header (title, icon,
 * description, the page's actions as data, an optional way back) inside the glowing `UiHeroFrame`, and a row of
 * headline figures in the default slot (`UiHeroMetric` tiles).
 *
 * Not the same as `UiPageHero`, which is the centred aurora band of the public pages with a display-size title; this one
 * is the compact framed header of the signed-in client area.
 */
import type { Component } from 'vue'
import type { UiHeaderAction } from '~/types/uiheaderaction'
import { UiTone } from '~/utils/ui/enums'

/** Props of UiPageHeroBand. */
interface Props {
  /** The page title, the h1. */
  title: string
  /** One sentence under the title. */
  description?: string
  /** Lucide icon beside the title. */
  icon?: Component
  /** Short uppercase label above the title, with a breathing dot. */
  eyebrow?: string
  /** The page's actions; buttons from `sm`, one menu on a phone. */
  actions?: UiHeaderAction[]
  /** Route of the way back; shown together with `backLabel`. */
  backTo?: string
  /** Name of the place the way back returns to. */
  backLabel?: string
  /** `data-testid` of the back link. */
  backTestid?: string
}

withDefaults(defineProps<Props>(), {
  description: undefined,
  icon: undefined,
  eyebrow: undefined,
  /**
   * Default for the actions.
   *
   * @returns A new empty list, so instances never share one.
   */
  actions: () => [],
  backTo: undefined,
  backLabel: undefined,
  backTestid: undefined,
})
</script>
